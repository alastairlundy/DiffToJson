using System.IO.Abstractions.TestingHelpers;
using System.Text;
using System.Text.Json;
using DiffToJsonLib.Reasoning;
using ModelsDotDevSharp;
using ModelsDotDevSharp.Contexts;
using MeAiReasoningEffort = Microsoft.Extensions.AI.ReasoningEffort;
using ReasoningEffort = DiffToJsonLib.Reasoning.ReasoningEffort;

namespace DiffToJsonLib.Tests.Reasoning;

public class ModelsDevJsonCompatibilityTests
{
    private const string ProviderId = "openai";
    private const string ModelId = "gpt-5";

    private static readonly string TestCacheDir = Path.Combine(
        Path.GetTempPath(),
        "difftojson-tests",
        Guid.NewGuid().ToString("N"));

    private static string CacheFilePath => Path.Combine(TestCacheDir, "api.json");

    private static string TimestampFilePath => Path.Combine(TestCacheDir, "api-fetched.txt");

    private static string CreateApiJson() =>
        """
        {
          "openai": {
            "id": "openai",
            "npm": "@ai-sdk/openai",
            "name": "OpenAI",
            "env": ["OPENAI_API_KEY"],
            "api": "https://api.example.com/v1",
            "doc": "https://docs.example.com",
            "models": {
              "gpt-5": {
                "id": "gpt-5",
                "name": "GPT-5",
                "description": "Reasoning model",
                "family": "gpt-5",
                "type": "text",
                "attachment": true,
                "temperature": false,
                "reasoning": true,
                "structured_output": true,
                "tool_call": true,
                "open_weights": false,
                "knowledge": "2025-09-30",
                "release_date": "2025-08-07",
                "last_updated": "2025-08-07",
                "status": "beta",
                "modalities": { "input": ["text", "image"], "output": ["text"] },
                "cost": { "input": 1.25, "output": 10.0, "cache_read": 0.125 },
                "limit": { "context": 400000, "output": 128000 },
                "reasoning_options": [
                  { "type": "effort", "values": ["low", "medium", "high"] }
                ]
              }
            }
          }
        }
        """;

    [Test]
    public async Task DeserializeApiJson_StringEnums_MapsEffortOption()
    {
        AIProviderInfo[]? providers = JsonSerializer.Deserialize(
            CreateApiJson(),
            ModelInfoJsonContext.Default.AIProviderInfoArray);

        await Assert.That(providers).IsNotNull();
        await Assert.That(providers.Length).IsEqualTo(1);
        await Assert.That(providers[0].Id).IsEqualTo(ProviderId);
        await Assert.That(providers[0].Models.Length).IsEqualTo(1);

        AIModelInfo model = providers[0].Models[0];
        await Assert.That(model.Id).IsEqualTo(ModelId);
        await Assert.That(model.Status).IsEqualTo(AIModelStatus.Beta);
        await Assert.That(model.SupportsReasoning).IsTrue();
        await Assert.That(model.ReasoningOptions).IsNotNull();
        await Assert.That(model.ReasoningOptions.Length).IsEqualTo(1);
        await Assert.That(model.ReasoningOptions[0].Type).IsEqualTo(AIModelReasoningOptionType.Effort);
        await Assert.That(model.ReasoningOptions[0].Values).IsEquivalentTo(["low", "medium", "high"]);
    }

    [Test]
    public async Task FreshCapabilityCache_StringEnums_DerivesEffortReasoningMatrix()
    {
        MockFileSystem fileSystem = new();
        fileSystem.Directory.CreateDirectory(TestCacheDir);
        fileSystem.File.WriteAllBytes(CacheFilePath, Encoding.UTF8.GetBytes(CreateApiJson()));
        fileSystem.File.WriteAllText(TimestampFilePath, DateTimeOffset.UtcNow.ToString("O"));

        CapabilityCache cache = new(fileSystem, TestCacheDir, new ThrowingFetcher());
        CapabilityCacheResult result = await cache.GetProviderInfosAsync();

        await Assert.That(result.Status).IsEqualTo(CacheStatus.Fresh);
        await Assert.That(result.Providers).IsNotNull();
        await Assert.That(result.Providers.Length).IsEqualTo(1);
        await Assert.That(result.Providers[0].Id).IsEqualTo(ProviderId);

        ModelsDevReasoningEffortMatrix matrix = new(cache);

        IReadOnlySet<ReasoningEffort> supported = await matrix.GetSupportedReasoningValuesAsync(ModelId);
        await Assert.That(supported.Count).IsEqualTo(4);
        await Assert.That(supported.Contains(ReasoningEffort.Auto)).IsTrue();
        await Assert.That(supported.Contains(ReasoningEffort.Low)).IsTrue();
        await Assert.That(supported.Contains(ReasoningEffort.Medium)).IsTrue();
        await Assert.That(supported.Contains(ReasoningEffort.High)).IsTrue();

        ReasoningOptionsResult highOptions =
            await matrix.GetChatOptionsAsync(ReasoningEffort.High, ProviderId, ModelId);
        await Assert.That(highOptions.Status).IsEqualTo(CacheStatus.Fresh);
        await Assert.That(highOptions.Options.Reasoning).IsNotNull();
        await Assert.That(highOptions.Options.Reasoning!.Effort).IsEqualTo(MeAiReasoningEffort.High);

        ReasoningOptionsResult autoOptions =
            await matrix.GetChatOptionsAsync(ReasoningEffort.Auto, ProviderId, ModelId);
        await Assert.That(autoOptions.Status).IsEqualTo(CacheStatus.Fresh);
        await Assert.That(autoOptions.Options.MaxOutputTokens).IsEqualTo(16_000);
    }
}
