using System.IO.Abstractions.TestingHelpers;
using DiffToJsonLib.Reasoning;
using Microsoft.Extensions.AI;
using MeaiReasoningEffort = Microsoft.Extensions.AI.ReasoningEffort;
using ReasoningEffort = DiffToJsonLib.Reasoning.ReasoningEffort;

namespace DiffToJsonLib.Tests.Reasoning;

public class ModelsDevReasoningEffortMatrixTests
{
    private static readonly byte[] MinimalProviderJson = ReasoningFixtures.CreateCatalogJson(
        new CatalogProvider("test-provider", []));

    // --- Type Effort ---

    [Test]
    public async Task EffortType_MapsValuesToReasoningEffort()
    {
        byte[] catalog = ReasoningFixtures.CreateCatalogJson(
            new CatalogProvider("openai",
            [
                new CatalogModel("gpt-4o", true, "effort", ["low", "medium", "high", "xhigh", "max"])
            ]));
        IReasoningEffortMatrix matrix = ReasoningFixtures.CreateFixture(catalog).Matrix;

        IReadOnlySet<ReasoningEffort> result = await matrix.GetSupportedReasoningValuesAsync("gpt-4o");

        await Assert.That(result.Count).IsEqualTo(6);
        await Assert.That(result.Contains(ReasoningEffort.Auto)).IsTrue();
        await Assert.That(result.Contains(ReasoningEffort.Low)).IsTrue();
        await Assert.That(result.Contains(ReasoningEffort.Medium)).IsTrue();
        await Assert.That(result.Contains(ReasoningEffort.High)).IsTrue();
        await Assert.That(result.Contains(ReasoningEffort.XHigh)).IsTrue();
        await Assert.That(result.Contains(ReasoningEffort.Max)).IsTrue();
    }

    [Test]
    public async Task EffortType_WithLimitedValues()
    {
        byte[] catalog = ReasoningFixtures.CreateCatalogJson(
            new CatalogProvider("anthropic",
            [
                new CatalogModel("claude-sonnet-4-5", true, "effort", ["low", "medium", "high"])
            ]));
        IReasoningEffortMatrix matrix = ReasoningFixtures.CreateFixture(catalog).Matrix;

        IReadOnlySet<ReasoningEffort> result = await matrix.GetSupportedReasoningValuesAsync("claude-sonnet-4-5");

        await Assert.That(result.Count).IsEqualTo(4);
        await Assert.That(result.Contains(ReasoningEffort.Auto)).IsTrue();
        await Assert.That(result.Contains(ReasoningEffort.Low)).IsTrue();
        await Assert.That(result.Contains(ReasoningEffort.Medium)).IsTrue();
        await Assert.That(result.Contains(ReasoningEffort.High)).IsTrue();
        await Assert.That(result.Contains(ReasoningEffort.XHigh)).IsFalse();
        await Assert.That(result.Contains(ReasoningEffort.Max)).IsFalse();
    }

    // --- Type Toggle ---

    [Test]
    public async Task ToggleType_YieldsOnOffSet()
    {
        byte[] catalog = ReasoningFixtures.CreateCatalogJson(
            new CatalogProvider("anthropic",
            [
                new CatalogModel("claude-sonnet-5", true, "toggle")
            ]));
        IReasoningEffortMatrix matrix = ReasoningFixtures.CreateFixture(catalog).Matrix;

        IReadOnlySet<ReasoningEffort> result = await matrix.GetSupportedReasoningValuesAsync("claude-sonnet-5");

        await Assert.That(result.Count).IsEqualTo(3);
        await Assert.That(result.Contains(ReasoningEffort.Auto)).IsTrue();
        await Assert.That(result.Contains(ReasoningEffort.On)).IsTrue();
        await Assert.That(result.Contains(ReasoningEffort.Off)).IsTrue();
    }

    // --- Type BudgetTokens ---

    [Test]
    public async Task BudgetTokensType_YieldsBudgetSet()
    {
        byte[] catalog = ReasoningFixtures.CreateCatalogJson(
            new CatalogProvider("anthropic",
            [
                new CatalogModel("claude-haiku-4-5", true, "budget_tokens")
            ]));
        IReasoningEffortMatrix matrix = ReasoningFixtures.CreateFixture(catalog).Matrix;

        IReadOnlySet<ReasoningEffort> result = await matrix.GetSupportedReasoningValuesAsync("claude-haiku-4-5");

        await Assert.That(result.Count).IsEqualTo(4);
        await Assert.That(result.Contains(ReasoningEffort.Auto)).IsTrue();
        await Assert.That(result.Contains(ReasoningEffort.On)).IsTrue();
        await Assert.That(result.Contains(ReasoningEffort.Off)).IsTrue();
        await Assert.That(result.Contains(ReasoningEffort.Low)).IsTrue();
    }

    // --- Missing model / missing options ---

    [Test]
    public async Task MissingModel_ReturnsAutoOnly()
    {
        byte[] catalog = ReasoningFixtures.CreateCatalogJson(new CatalogProvider("openai", []));
        IReasoningEffortMatrix matrix = ReasoningFixtures.CreateFixture(catalog).Matrix;

        IReadOnlySet<ReasoningEffort> result = await matrix.GetSupportedReasoningValuesAsync("nonexistent-model");

        await Assert.That(result.Count).IsEqualTo(1);
        await Assert.That(result.Contains(ReasoningEffort.Auto)).IsTrue();
    }

    [Test]
    public async Task ModelWithNoReasoningOptions_ReturnsAutoOnly()
    {
        byte[] catalog = ReasoningFixtures.CreateCatalogJson(
            new CatalogProvider("openai", [new CatalogModel("some-model", false)]));
        IReasoningEffortMatrix matrix = ReasoningFixtures.CreateFixture(catalog).Matrix;

        IReadOnlySet<ReasoningEffort> result = await matrix.GetSupportedReasoningValuesAsync("some-model");

        await Assert.That(result.Count).IsEqualTo(1);
        await Assert.That(result.Contains(ReasoningEffort.Auto)).IsTrue();
    }

    // --- ProducesReasoningOnAuto ---

    [Test]
    public async Task SupportsReasoningTrue_ProducesReasoningOnAuto()
    {
        byte[] catalog = ReasoningFixtures.CreateCatalogJson(
            new CatalogProvider("openai",
            [
                new CatalogModel("gpt-4o", true, "effort", ["low", "high"])
            ]));
        IReasoningEffortMatrix matrix = ReasoningFixtures.CreateFixture(catalog).Matrix;

        ChatOptions options = (await matrix.GetChatOptionsAsync(ReasoningEffort.Auto, "openai", "gpt-4o")).Options;

        await Assert.That(options.MaxOutputTokens).IsEqualTo(16_000);
    }

    [Test]
    public async Task SupportsReasoningFalse_DoesNotProduceReasoningOnAuto()
    {
        byte[] catalog = ReasoningFixtures.CreateCatalogJson(
            new CatalogProvider("deepseek",
            [
                new CatalogModel("deepseek-chat", false, "toggle")
            ]));
        IReasoningEffortMatrix matrix = ReasoningFixtures.CreateFixture(catalog).Matrix;

        ChatOptions options = (await matrix.GetChatOptionsAsync(ReasoningEffort.Auto, "deepseek", "deepseek-chat")).Options;

        await Assert.That(options.MaxOutputTokens).IsEqualTo(8_000);
    }

    // --- Exceptions table ---

    [Test]
    public async Task MiniMaxM1_ExceptionReturnsFalse()
    {
        byte[] catalog = ReasoningFixtures.CreateCatalogJson(
            new CatalogProvider("minimax",
            [
                new CatalogModel("minimax-m1", true, "toggle")
            ]));
        IReasoningEffortMatrix matrix = ReasoningFixtures.CreateFixture(catalog).Matrix;

        ChatOptions options = (await matrix.GetChatOptionsAsync(ReasoningEffort.Auto, "minimax", "minimax-m1")).Options;

        await Assert.That(options.MaxOutputTokens).IsEqualTo(8_000);
    }

    [Test]
    public async Task MiniMaxM3_ExceptionReturnsFalse()
    {
        byte[] catalog = ReasoningFixtures.CreateCatalogJson(
            new CatalogProvider("minimax",
            [
                new CatalogModel("minimax-m3", true, "toggle")
            ]));
        IReasoningEffortMatrix matrix = ReasoningFixtures.CreateFixture(catalog).Matrix;

        ChatOptions options = (await matrix.GetChatOptionsAsync(ReasoningEffort.Auto, "minimax", "minimax-m3")).Options;

        await Assert.That(options.MaxOutputTokens).IsEqualTo(8_000);
    }

    [Test]
    public async Task DeepseekChat_ExceptionReturnsFalse()
    {
        byte[] catalog = ReasoningFixtures.CreateCatalogJson(
            new CatalogProvider("deepseek",
            [
                new CatalogModel("deepseek-chat", true, "toggle")
            ]));
        IReasoningEffortMatrix matrix = ReasoningFixtures.CreateFixture(catalog).Matrix;

        ChatOptions options = (await matrix.GetChatOptionsAsync(ReasoningEffort.Auto, "deepseek", "deepseek-chat")).Options;

        await Assert.That(options.MaxOutputTokens).IsEqualTo(8_000);
    }

    // --- GetReasoningType ---

    [Test]
    public async Task GetReasoningType_ReturnsEffortForEffortModel()
    {
        byte[] catalog = ReasoningFixtures.CreateCatalogJson(
            new CatalogProvider("openai",
            [
                new CatalogModel("gpt-4o", true, "effort", ["low", "high"])
            ]));
        IReasoningEffortMatrix matrix = ReasoningFixtures.CreateFixture(catalog).Matrix;

        ChatOptions options = (await matrix.GetChatOptionsAsync(ReasoningEffort.High, "openai", "gpt-4o")).Options;

        await Assert.That(options.Reasoning).IsNotNull();
        await Assert.That(options.Reasoning.Effort).IsEqualTo(MeaiReasoningEffort.High);
        await Assert.That(options.AdditionalProperties).IsNull();
    }

    [Test]
    public async Task GetReasoningType_ReturnsNullForMissingModel()
    {
        byte[] catalog = ReasoningFixtures.CreateCatalogJson(new CatalogProvider("openai", []));
        IReasoningEffortMatrix matrix = ReasoningFixtures.CreateFixture(catalog).Matrix;

        ChatOptions options = (await matrix.GetChatOptionsAsync(ReasoningEffort.High, "openai", "nonexistent")).Options;

        await Assert.That(options.Reasoning).IsNull();
        await Assert.That(options.AdditionalProperties).IsNull();
    }

    // --- Provider mapping ---

    [Test]
    public async Task ProviderMapping_OllamaResolvesToOllamaCloud()
    {
        byte[] catalog = ReasoningFixtures.CreateCatalogJson(
            new CatalogProvider("ollama-cloud", [new CatalogModel("qwen3", true, "toggle")]));
        IReasoningEffortMatrix matrix = ReasoningFixtures.CreateFixture(catalog).Matrix;

        IReadOnlySet<ReasoningEffort> result = await matrix.GetSupportedReasoningValuesAsync("qwen3");
        ChatOptions options = (await matrix.GetChatOptionsAsync(ReasoningEffort.On, "ollama", "qwen3")).Options;
        IDictionary<string, object>? kwargs = options.AdditionalProperties["chat_template_kwargs"] as IDictionary<string, object>;

        await Assert.That(result.Count).IsEqualTo(3);
        await Assert.That(result.Contains(ReasoningEffort.On)).IsTrue();
        await Assert.That(result.Contains(ReasoningEffort.Off)).IsTrue();
        await Assert.That((bool)kwargs["enable_thinking"]).IsTrue();
    }

    // --- Fallback ---

    [Test]
    public async Task UnknownProvider_FallsBackToAutoOnly()
    {
        byte[] catalog = ReasoningFixtures.CreateCatalogJson(new CatalogProvider("unknown-provider", []));
        IReasoningEffortMatrix matrix = ReasoningFixtures.CreateFixture(catalog).Matrix;

        IReadOnlySet<ReasoningEffort> result = await matrix.GetSupportedReasoningValuesAsync("gpt-4o");
        ReasoningOptionsResult optionsResult = await matrix.GetChatOptionsAsync(ReasoningEffort.High, "unknown-provider", "gpt-4o");

        await Assert.That(result.Count).IsEqualTo(1);
        await Assert.That(result.Contains(ReasoningEffort.Auto)).IsTrue();
        await Assert.That(optionsResult.Status).IsEqualTo(CacheStatus.Fresh);
        await Assert.That(optionsResult.Options.Reasoning).IsNull();
        await Assert.That(optionsResult.Options.AdditionalProperties).IsNull();
    }

    // --- Empty cache ---

    [Test]
    public async Task EmptyCache_ReturnsAutoOnly()
    {
        IReasoningEffortMatrix matrix = ReasoningFixtures.CreateFixture(ReasoningFixtures.CreateCatalogJson()).Matrix;

        IReadOnlySet<ReasoningEffort> result = await matrix.GetSupportedReasoningValuesAsync("gpt-4o");

        await Assert.That(result.Count).IsEqualTo(1);
        await Assert.That(result.Contains(ReasoningEffort.Auto)).IsTrue();
    }

    // --- Async query paths ---

    [Test]
    public async Task GetSupportedReasoningValuesAsync_ReturnsConsistentValues()
    {
        byte[] catalog = ReasoningFixtures.CreateCatalogJson(
            new CatalogProvider("openai",
            [
                new CatalogModel("gpt-4o", true, "effort", ["low", "medium", "high"])
            ]));
        IReasoningEffortMatrix matrix = ReasoningFixtures.CreateFixture(catalog).Matrix;

        IReadOnlySet<ReasoningEffort> first = await matrix.GetSupportedReasoningValuesAsync("gpt-4o");
        IReadOnlySet<ReasoningEffort> second = await matrix.GetSupportedReasoningValuesAsync("gpt-4o");

        await Assert.That(first.Count).IsEqualTo(4);
        await Assert.That(first.SetEquals(second)).IsTrue();
    }

    [Test]
    public async Task CacheBackedMatrix_UnavailableCache_ReturnsAutoOnly()
    {
        MockFileSystem fileSystem = new();
        ReasoningFixture fixture = ReasoningFixtures.CreateFixture(fileSystem, new ThrowingFetcher());

        IReadOnlySet<ReasoningEffort> result = await fixture.Matrix.GetSupportedReasoningValuesAsync("gpt-4o");
        ReasoningOptionsResult optionsResult = await fixture.Matrix.GetChatOptionsAsync(ReasoningEffort.High, "openai", "gpt-4o");

        await Assert.That(result.Count).IsEqualTo(1);
        await Assert.That(result.Contains(ReasoningEffort.Auto)).IsTrue();
        await Assert.That(optionsResult.Status).IsEqualTo(CacheStatus.Unavailable);
        await Assert.That(optionsResult.Options.Reasoning).IsNull();
        await Assert.That(optionsResult.Options.AdditionalProperties).IsNull();
    }

    [Test]
    public async Task CacheBackedMatrix_AsyncProbe_CapturesStatus()
    {
        MockFileSystem fileSystem = new();
        ThrowingFetcher fetcher = new();
        ReasoningFixture fixture = ReasoningFixtures.CreateFixture(fileSystem, fetcher);
        fixture.SeedCache(MinimalProviderJson, DateTimeOffset.UtcNow.AddDays(-2));

        ReasoningOptionsResult first = await fixture.Matrix.GetChatOptionsAsync(ReasoningEffort.Auto, "test-provider", "some-model");
        ReasoningOptionsResult second = await fixture.Matrix.GetChatOptionsAsync(ReasoningEffort.Auto, "test-provider", "some-model");

        await Assert.That(first.Status).IsEqualTo(CacheStatus.Stale);
        await Assert.That(second.Status).IsEqualTo(CacheStatus.Stale);
        await Assert.That(fetcher.CallCount).IsEqualTo(1);
    }

    [Test]
    public async Task CacheBackedMatrix_RefreshesSnapshot_WhenCacheTtlExpires()
    {
        MutableTimeProvider timeProvider = new(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        StubFetcher fetcher = new(ReasoningFixtures.CreateCatalogJson(
            new CatalogProvider("openai",
            [
                new CatalogModel("gpt-4o", true, "effort", ["low"])
            ])));
        ReasoningFixture fixture = ReasoningFixtures.CreateFixture(new MockFileSystem(), fetcher, timeProvider);

        IReadOnlySet<ReasoningEffort> initial = await fixture.Matrix.GetSupportedReasoningValuesAsync("gpt-4o");
        await Assert.That(initial.Contains(ReasoningEffort.Low)).IsTrue();
        await Assert.That(initial.Contains(ReasoningEffort.High)).IsFalse();

        fetcher.Payload = ReasoningFixtures.CreateCatalogJson(
            new CatalogProvider("openai",
            [
                new CatalogModel("gpt-4o", true, "effort", ["high"])
            ]));
        timeProvider.Advance(TimeSpan.FromHours(25));

        IReadOnlySet<ReasoningEffort> refreshed = await fixture.Matrix.GetSupportedReasoningValuesAsync("gpt-4o");

        await Assert.That(fetcher.CallCount).IsEqualTo(2);
        await Assert.That(refreshed.Contains(ReasoningEffort.High)).IsTrue();
        await Assert.That(refreshed.Contains(ReasoningEffort.Low)).IsFalse();
    }

    [Test]
    public async Task CacheBackedMatrix_RetriesAfterUnavailableNegativeTtlExpires()
    {
        MutableTimeProvider timeProvider = new(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        FlakyFetcher fetcher = new(ReasoningFixtures.CreateCatalogJson(
            new CatalogProvider("openai",
            [
                new CatalogModel("gpt-4o", true, "effort", ["low"])
            ])));
        ReasoningFixture fixture = ReasoningFixtures.CreateFixture(new MockFileSystem(), fetcher, timeProvider);

        ReasoningOptionsResult unavailable = await fixture.Matrix.GetChatOptionsAsync(
            ReasoningEffort.Low, "openai", "gpt-4o");

        await Assert.That(unavailable.Status).IsEqualTo(CacheStatus.Unavailable);
        await Assert.That(unavailable.Options.Reasoning).IsNull();
        await Assert.That(fetcher.CallCount).IsEqualTo(1);

        fetcher.Fail = false;
        timeProvider.Advance(TimeSpan.FromMinutes(6));

        ReasoningOptionsResult recovered = await fixture.Matrix.GetChatOptionsAsync(
            ReasoningEffort.Low, "openai", "gpt-4o");

        await Assert.That(recovered.Status).IsEqualTo(CacheStatus.Fresh);
        await Assert.That(fetcher.CallCount).IsEqualTo(2);
        await Assert.That(recovered.Options.Reasoning).IsNotNull();
        await Assert.That(recovered.Options.Reasoning.Effort).IsEqualTo(MeaiReasoningEffort.Low);
    }

    [Test]
    public async Task CacheBackedMatrix_GetSupportedReasoningValuesAsync_LoadsCatalogFromCache()
    {
        MockFileSystem fileSystem = new();
        ThrowingFetcher fetcher = new();
        ReasoningFixture fixture = ReasoningFixtures.CreateFixture(fileSystem, fetcher);
        fixture.SeedCache(MinimalProviderJson, DateTimeOffset.UtcNow.AddDays(-2));

        IReadOnlySet<ReasoningEffort> result = await fixture.Matrix.GetSupportedReasoningValuesAsync("some-model");
        ReasoningOptionsResult optionsResult = await fixture.Matrix.GetChatOptionsAsync(ReasoningEffort.High, "test-provider", "some-model");

        await Assert.That(result.Count).IsEqualTo(1);
        await Assert.That(result.Contains(ReasoningEffort.Auto)).IsTrue();
        await Assert.That(optionsResult.Status).IsEqualTo(CacheStatus.Stale);
        await Assert.That(fetcher.CallCount).IsEqualTo(1);
    }
}
