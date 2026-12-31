using DiffToJsonLib.Reasoning;
using ReasoningEffort = DiffToJsonLib.Reasoning.ReasoningEffort;

namespace DiffToJsonLib.Tests.Reasoning;

public class ModelIdNormalizerTests
{
    private static readonly CatalogProvider Qwen35 = new(
        "ollama-cloud", [new CatalogModel("qwen3.5", true, "toggle")]);

    private static readonly CatalogProvider Qwen359B = new(
        "ollama-cloud", [new CatalogModel("qwen3.5-9b", true, "toggle")]);

    private static readonly CatalogProvider Qwen3540B = new(
        "ollama-cloud", [new CatalogModel("qwen3.5-40b", true, "toggle")]);

    private static readonly CatalogProvider Qwen35RawSize = new(
        "ollama-cloud", [new CatalogModel("qwen3.5:9b", true, "effort", ["high"])]);

    private static readonly CatalogProvider[] EmptyVariantsCatalog =
    [
        new CatalogProvider("ollama-cloud",
        [
            new CatalogModel("qwen3.5", true, "toggle"),
            new CatalogModel("qwen3.5:9b", true, "effort", ["high"])
        ])
    ];

    private static readonly CatalogProvider[] CustomSuffixCatalog =
    [
        new CatalogProvider("ollama-cloud",
        [
            new CatalogModel("qwen3.5", true, "toggle"),
            new CatalogModel("qwen3.5:custom", true, "effort", ["low"])
        ])
    ];

    private static readonly CatalogProvider[] GptCatalog =
    [
        new CatalogProvider("openai",
        [
            new CatalogModel("gpt-4o", true, "effort", ["low"]),
            new CatalogModel("gpt-4o-mini", true, "toggle")
        ])
    ];

    private static Task<IReadOnlySet<ReasoningEffort>> ResolveAsync(
        string? rawModel, params CatalogProvider[] providers) =>
        ReasoningFixtures.CreateFixture(ReasoningFixtures.CreateCatalogJson(providers))
            .Matrix.GetSupportedReasoningValuesAsync(rawModel!);

    private static async Task AssertSetAsync(
        IReadOnlySet<ReasoningEffort> actual, params ReasoningEffort[] expected)
    {
        await Assert.That(actual.Count).IsEqualTo(expected.Length);
        foreach (ReasoningEffort effort in expected)
            await Assert.That(actual.Contains(effort)).IsTrue();
    }

    [Test]
    public async Task StripCloudSuffix_RemovesColonCloud()
    {
        IReadOnlySet<ReasoningEffort> result = await ResolveAsync("qwen3.5:cloud", Qwen35);
        await AssertSetAsync(result, ReasoningEffort.Auto, ReasoningEffort.On, ReasoningEffort.Off);
    }

    [Test]
    public async Task StripCloudSuffix_CaseInsensitive()
    {
        IReadOnlySet<ReasoningEffort> result = await ResolveAsync("qwen3.5:Cloud", Qwen35);
        await AssertSetAsync(result, ReasoningEffort.Auto, ReasoningEffort.On, ReasoningEffort.Off);
    }

    [Test]
    public async Task StripQuantizationSuffix_Q4Km()
    {
        IReadOnlySet<ReasoningEffort> result = await ResolveAsync("qwen3.5:q4_k_m", Qwen35);
        await AssertSetAsync(result, ReasoningEffort.Auto, ReasoningEffort.On, ReasoningEffort.Off);
    }

    [Test]
    public async Task StripQuantizationSuffix_Q80()
    {
        IReadOnlySet<ReasoningEffort> result = await ResolveAsync("qwen3.5:q8_0", Qwen35);
        await AssertSetAsync(result, ReasoningEffort.Auto, ReasoningEffort.On, ReasoningEffort.Off);
    }

    [Test]
    public async Task StripQuantizationSuffix_Mlx()
    {
        IReadOnlySet<ReasoningEffort> result = await ResolveAsync("qwen3.5:mlx", Qwen35);
        await AssertSetAsync(result, ReasoningEffort.Auto, ReasoningEffort.On, ReasoningEffort.Off);
    }

    [Test]
    public async Task StripQuantizationSuffix_Fp16()
    {
        IReadOnlySet<ReasoningEffort> result = await ResolveAsync("qwen3.5:fp16", Qwen35);
        await AssertSetAsync(result, ReasoningEffort.Auto, ReasoningEffort.On, ReasoningEffort.Off);
    }

    [Test]
    public async Task StripQuantizationSuffix_Bf16()
    {
        IReadOnlySet<ReasoningEffort> result = await ResolveAsync("qwen3.5:bf16", Qwen35);
        await AssertSetAsync(result, ReasoningEffort.Auto, ReasoningEffort.On, ReasoningEffort.Off);
    }

    [Test]
    public async Task SizeSuffixTranslatesToDash_WhenVariantExists()
    {
        IReadOnlySet<ReasoningEffort> result = await ResolveAsync("qwen3.5:9b", Qwen359B);
        await AssertSetAsync(result, ReasoningEffort.Auto, ReasoningEffort.On, ReasoningEffort.Off);
    }

    [Test]
    public async Task SizeSuffixTranslatesToDash_40b()
    {
        IReadOnlySet<ReasoningEffort> result = await ResolveAsync("qwen3.5:40b", Qwen3540B);
        await AssertSetAsync(result, ReasoningEffort.Auto, ReasoningEffort.On, ReasoningEffort.Off);
    }

    [Test]
    public async Task SizeSuffixReturnsNull_WhenVariantDoesNotExist()
    {
        IReadOnlySet<ReasoningEffort> result = await ResolveAsync("qwen3.5:4b", Qwen359B);
        await AssertSetAsync(result, ReasoningEffort.Auto);
    }

    [Test]
    public async Task NoColon_ReturnsModelIdUnchanged()
    {
        IReadOnlySet<ReasoningEffort> result = await ResolveAsync("gpt-4o", GptCatalog);
        await AssertSetAsync(result, ReasoningEffort.Auto, ReasoningEffort.Low);
    }

    [Test]
    public async Task NullInput_ReturnsNull()
    {
        IReadOnlySet<ReasoningEffort> result = await ResolveAsync(null!, Qwen35);
        await AssertSetAsync(result, ReasoningEffort.Auto);
    }

    [Test]
    public async Task EmptyInput_ReturnsNull()
    {
        IReadOnlySet<ReasoningEffort> result = await ResolveAsync(string.Empty, Qwen35);
        await AssertSetAsync(result, ReasoningEffort.Auto);
    }

    [Test]
    public async Task CloudThenQuantization_BothStripped()
    {
        IReadOnlySet<ReasoningEffort> result = await ResolveAsync("qwen3.5:cloud:q4_k_m", Qwen35);
        await AssertSetAsync(result, ReasoningEffort.Auto, ReasoningEffort.On, ReasoningEffort.Off);
    }

    [Test]
    public async Task UnknownQuantizationSuffix_KeptAsIs()
    {
        IReadOnlySet<ReasoningEffort> result = await ResolveAsync("qwen3.5:custom", CustomSuffixCatalog);
        await AssertSetAsync(result, ReasoningEffort.Auto, ReasoningEffort.Low);
    }

    [Test]
    public async Task NullVariants_SizeSuffixKeptAsIs()
    {
        IReadOnlySet<ReasoningEffort> result = await ResolveAsync("qwen3.5:9b", Qwen35RawSize);
        await AssertSetAsync(result, ReasoningEffort.Auto, ReasoningEffort.High);
    }

    [Test]
    public async Task EmptyVariants_SizeSuffixKeptAsIs()
    {
        IReadOnlySet<ReasoningEffort> result = await ResolveAsync("qwen3.5:9b", EmptyVariantsCatalog);
        await AssertSetAsync(result, ReasoningEffort.Auto, ReasoningEffort.High);
    }

    [Test]
    public async Task QuantizationThenSizeSuffix_QuantizationStripped_SizeTranslated()
    {
        IReadOnlySet<ReasoningEffort> result = await ResolveAsync("qwen3.5:9b:q4_k_m", Qwen359B);
        await AssertSetAsync(result, ReasoningEffort.Auto, ReasoningEffort.On, ReasoningEffort.Off);
    }

    [Test]
    public async Task CloudThenSizeSuffix_SizeTranslated()
    {
        IReadOnlySet<ReasoningEffort> result = await ResolveAsync("qwen3.5:cloud:9b", Qwen359B);
        await AssertSetAsync(result, ReasoningEffort.Auto, ReasoningEffort.On, ReasoningEffort.Off);
    }

    [Test]
    public async Task AvailableVariantsMatching_ReturnsModelId()
    {
        IReadOnlySet<ReasoningEffort> result = await ResolveAsync("gpt-4o", GptCatalog);
        await AssertSetAsync(result, ReasoningEffort.Auto, ReasoningEffort.Low);
    }

    [Test]
    public async Task AvailableVariantsNotMatching_ReturnsNull()
    {
        IReadOnlySet<ReasoningEffort> result = await ResolveAsync("gpt-5", GptCatalog);
        await AssertSetAsync(result, ReasoningEffort.Auto);
    }
}
