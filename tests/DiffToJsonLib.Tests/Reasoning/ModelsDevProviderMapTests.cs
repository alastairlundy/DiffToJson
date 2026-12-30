using DiffToJsonLib.Reasoning;
using Microsoft.Extensions.AI;
using MeaiReasoningEffort = Microsoft.Extensions.AI.ReasoningEffort;
using ReasoningEffort = DiffToJsonLib.Reasoning.ReasoningEffort;

namespace DiffToJsonLib.Tests.Reasoning;

public class ModelsDevProviderMapTests
{
    private static readonly byte[] CatalogJson = ReasoningFixtures.CreateCatalogJson(
        new CatalogProvider("openai",
        [
            new CatalogModel("gpt-4o", true, "effort", ["low", "medium", "high"])
        ]),
        new CatalogProvider("anthropic",
        [
            new CatalogModel("claude-sonnet-4.6", true, "effort", ["low", "medium", "high"])
        ]),
        new CatalogProvider("openrouter",
        [
            new CatalogModel("openrouter-model", true, "toggle")
        ]),
        new CatalogProvider("ollama-cloud",
        [
            new CatalogModel("qwen3", true, "toggle")
        ]));

    private static Task<ReasoningOptionsResult> GetOptionsAsync(
        ReasoningEffort effort, string? provider, string model) =>
        ReasoningFixtures.CreateFixture(CatalogJson).Matrix
            .GetChatOptionsAsync(effort, provider!, model);

    [Test]
    public async Task OpenAi_MapsToOpenAi()
    {
        ReasoningOptionsResult result = await GetOptionsAsync(ReasoningEffort.High, "openai", "gpt-4o");

        await Assert.That(result.Status).IsEqualTo(CacheStatus.Fresh);
        await Assert.That(result.Options.Reasoning).IsNotNull();
        await Assert.That(result.Options.Reasoning.Effort).IsEqualTo(MeaiReasoningEffort.High);
        await Assert.That(result.Options.AdditionalProperties).IsNull();
    }

    [Test]
    public async Task Anthropic_MapsToAnthropic()
    {
        ReasoningOptionsResult result = await GetOptionsAsync(ReasoningEffort.High, "anthropic", "claude-sonnet-4.6");

        await Assert.That(result.Status).IsEqualTo(CacheStatus.Fresh);
        await Assert.That(result.Options.Reasoning).IsNull();
        await Assert.That(result.Options.AdditionalProperties["reasoning_effort"]).IsEqualTo("high");
    }

    [Test]
    public async Task OpenRouter_MapsToOpenRouter()
    {
        ReasoningOptionsResult result = await GetOptionsAsync(ReasoningEffort.On, "openrouter", "openrouter-model");

        await Assert.That(result.Status).IsEqualTo(CacheStatus.Fresh);
        await Assert.That(result.Options.AdditionalProperties["thinking"]).IsEqualTo("enabled");
        await Assert.That(result.Options.AdditionalProperties.ContainsKey("chat_template_kwargs")).IsFalse();
    }

    [Test]
    public async Task Ollama_MapsToOllamaCloud()
    {
        ReasoningOptionsResult result = await GetOptionsAsync(ReasoningEffort.On, "ollama", "qwen3");
        IDictionary<string, object>? kwargs = result.Options.AdditionalProperties["chat_template_kwargs"] as IDictionary<string, object>;

        await Assert.That(result.Status).IsEqualTo(CacheStatus.Fresh);
        await Assert.That(kwargs).IsNotNull();
        await Assert.That((bool)kwargs["enable_thinking"]).IsTrue();
        await Assert.That(result.Options.AdditionalProperties.ContainsKey("thinking")).IsFalse();
    }

    [Test]
    public async Task OllamaCloud_MapsToOllamaCloud()
    {
        ReasoningOptionsResult result = await GetOptionsAsync(ReasoningEffort.On, "ollama-cloud", "qwen3");
        IDictionary<string, object>? kwargs = result.Options.AdditionalProperties["chat_template_kwargs"] as IDictionary<string, object>;

        await Assert.That(result.Status).IsEqualTo(CacheStatus.Fresh);
        await Assert.That(kwargs).IsNotNull();
        await Assert.That((bool)kwargs["enable_thinking"]).IsTrue();
        await Assert.That(result.Options.AdditionalProperties.ContainsKey("thinking")).IsFalse();
    }

    [Test]
    public async Task UnknownProvider_ReturnsFalse()
    {
        ReasoningOptionsResult result = await GetOptionsAsync(ReasoningEffort.On, "unknown-provider", "qwen3");

        await Assert.That(result.Status).IsEqualTo(CacheStatus.Fresh);
        await Assert.That(result.Options.AdditionalProperties["thinking"]).IsEqualTo("true");
        await Assert.That(result.Options.AdditionalProperties.ContainsKey("chat_template_kwargs")).IsFalse();
    }

    [Test]
    public async Task NullProvider_ReturnsFalse()
    {
        ReasoningOptionsResult result = await GetOptionsAsync(ReasoningEffort.On, null, "qwen3");

        await Assert.That(result.Status).IsEqualTo(CacheStatus.Fresh);
        await Assert.That(result.Options.AdditionalProperties["thinking"]).IsEqualTo("true");
        await Assert.That(result.Options.AdditionalProperties.ContainsKey("chat_template_kwargs")).IsFalse();
    }

    [Test]
    public async Task EmptyProvider_ReturnsFalse()
    {
        ReasoningOptionsResult result = await GetOptionsAsync(ReasoningEffort.On, string.Empty, "qwen3");

        await Assert.That(result.Status).IsEqualTo(CacheStatus.Fresh);
        await Assert.That(result.Options.AdditionalProperties["thinking"]).IsEqualTo("true");
        await Assert.That(result.Options.AdditionalProperties.ContainsKey("chat_template_kwargs")).IsFalse();
    }

    [Test]
    public async Task CaseInsensitive_Lookup()
    {
        ReasoningOptionsResult upper = await GetOptionsAsync(ReasoningEffort.High, "OPENAI", "gpt-4o");
        ReasoningOptionsResult lower = await GetOptionsAsync(ReasoningEffort.High, "openai", "gpt-4o");

        await Assert.That(upper.Options.Reasoning.Effort).IsEqualTo(lower.Options.Reasoning?.Effort);
        await Assert.That(upper.Options.MaxOutputTokens).IsEqualTo(lower.Options.MaxOutputTokens);
    }
}
