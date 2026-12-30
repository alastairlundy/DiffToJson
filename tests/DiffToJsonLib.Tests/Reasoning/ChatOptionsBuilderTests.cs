using DiffToJsonLib.Reasoning;
using Microsoft.Extensions.AI;
using MeaiReasoningEffort = Microsoft.Extensions.AI.ReasoningEffort;
using ReasoningEffort = DiffToJsonLib.Reasoning.ReasoningEffort;

namespace DiffToJsonLib.Tests.Reasoning;

public class ChatOptionsBuilderTests
{
    private static readonly byte[] CatalogJson = ReasoningFixtures.CreateCatalogJson(
        new CatalogProvider("openai",
        [
            new CatalogModel("gpt-4o", true, "effort", ["low", "medium", "high", "xhigh", "max"]),
            new CatalogModel("gpt-4o-mini", true, "effort", ["low", "medium", "high", "xhigh", "max"]),
            new CatalogModel("gpt-4.1", true, "effort", ["low", "medium", "high", "xhigh", "max"]),
            new CatalogModel("gpt-4.1-mini", true, "effort", ["low", "medium", "high", "xhigh", "max"]),
            new CatalogModel("gpt-4.1-nano", true, "effort", ["low", "medium", "high", "xhigh", "max"]),
            new CatalogModel("gpt-4.5", true, "effort", ["low", "medium", "high", "xhigh", "max"]),
            new CatalogModel("gpt-5", true, "effort", ["low", "medium", "high", "xhigh", "max"]),
            new CatalogModel("gpt-5.1", true, "effort", ["low", "medium", "high", "xhigh", "max"]),
            new CatalogModel("gpt-5.2", true, "effort", ["low", "medium", "high", "xhigh", "max"]),
            new CatalogModel("gpt-5-chat", true, "effort", ["low", "medium", "high", "xhigh", "max"]),
        ]),
        new CatalogProvider("anthropic",
        [
            new CatalogModel("claude-sonnet-4-5", true, "budget_tokens"),
            new CatalogModel("claude-opus-4-5", true, "budget_tokens"),
            new CatalogModel("claude-haiku-4-5", true, "budget_tokens"),
            new CatalogModel("claude-sonnet-4.6", true, "effort", ["low", "medium", "high", "xhigh", "max"]),
            new CatalogModel("claude-opus-4.6", true, "effort", ["low", "medium", "high", "xhigh", "max"]),
            new CatalogModel("claude-sonnet-5", true, "effort", ["low", "medium", "high", "xhigh", "max"]),
            new CatalogModel("claude-unknown-model", true, "effort", ["low", "medium", "high", "xhigh", "max"]),
        ]),
        new CatalogProvider("ollama-cloud",
        [
            new CatalogModel("qwen3", true, "toggle"),
        ]),
        new CatalogProvider("minimax",
        [
            new CatalogModel("minimax-m3", true, "toggle"),
        ]),
        new CatalogProvider("deepseek",
        [
            new CatalogModel("deepseek-chat", false, "toggle"),
            new CatalogModel("deepseek-v3", false, "toggle"),
            new CatalogModel("deepseek-v3.1", true, "effort", ["low"]),
            new CatalogModel("deepseek-v4", true, "effort", ["low", "high", "max"]),
        ]));

    private static Task<ReasoningOptionsResult> GetOptionsAsync(
        ReasoningEffort effort, string provider, string model) =>
        ReasoningFixtures.CreateFixture(CatalogJson).Matrix.GetChatOptionsAsync(effort, provider, model);

    // --- OpenAI Effort dispatch ---

    [Test]
    public async Task OpenAi_SetsReasoningEffort_Low()
    {
        ChatOptions result = (await GetOptionsAsync(ReasoningEffort.Low, "openai", "gpt-4o")).Options;

        await Assert.That(result.Reasoning).IsNotNull();
        await Assert.That(result.Reasoning.Effort).IsEqualTo(MeaiReasoningEffort.Low);
    }

    [Test]
    public async Task OpenAi_SetsReasoningEffort_Medium()
    {
        ReasoningOptionsResult response = await GetOptionsAsync(ReasoningEffort.Medium, "openai", "gpt-5");
        ChatOptions result = response.Options;

        await Assert.That(response.Status).IsEqualTo(CacheStatus.Fresh);
        await Assert.That(result.Reasoning).IsNotNull();
        await Assert.That(result.Reasoning.Effort).IsEqualTo(MeaiReasoningEffort.Medium);
    }

    [Test]
    public async Task OpenAi_SetsReasoningEffort_High()
    {
        ChatOptions result = (await GetOptionsAsync(ReasoningEffort.High, "openai", "gpt-4.1")).Options;

        await Assert.That(result.Reasoning).IsNotNull();
        await Assert.That(result.Reasoning.Effort).IsEqualTo(MeaiReasoningEffort.High);
    }

    [Test]
    public async Task OpenAi_SetsReasoningEffort_XHigh()
    {
        ChatOptions result = (await GetOptionsAsync(ReasoningEffort.XHigh, "openai", "gpt-5.2")).Options;

        await Assert.That(result.Reasoning).IsNotNull();
        await Assert.That(result.Reasoning.Effort).IsEqualTo(MeaiReasoningEffort.ExtraHigh);
    }

    [Test]
    public async Task OpenAi_Off_SetsEffortNone()
    {
        ChatOptions result = (await GetOptionsAsync(ReasoningEffort.Off, "openai", "gpt-4o")).Options;

        await Assert.That(result.Reasoning).IsNotNull();
        await Assert.That(result.Reasoning.Effort).IsEqualTo(MeaiReasoningEffort.None);
    }

    [Test]
    public async Task OpenAi_Auto_SetsMedium()
    {
        ChatOptions result = (await GetOptionsAsync(ReasoningEffort.Auto, "openai", "gpt-4o")).Options;

        await Assert.That(result.Reasoning).IsNotNull();
        await Assert.That(result.Reasoning.Effort).IsEqualTo(MeaiReasoningEffort.Medium);
    }

    // --- OpenAI Chat (Effort type) ---

    [Test]
    public async Task OpenAiChat_EffortType_DelegatesToOpenAiEffort()
    {
        ChatOptions adaptive = (await GetOptionsAsync(ReasoningEffort.High, "openai", "gpt-5-chat")).Options;
        ChatOptions standard = (await GetOptionsAsync(ReasoningEffort.High, "openai", "gpt-5")).Options;

        await Assert.That(adaptive.Reasoning).IsNotNull();
        await Assert.That(adaptive.Reasoning.Effort).IsEqualTo(standard.Reasoning?.Effort);
    }

    [Test]
    public async Task OpenAiChat_Off_SetsEffortNone()
    {
        ChatOptions result = (await GetOptionsAsync(ReasoningEffort.Off, "openai", "gpt-5-chat")).Options;

        await Assert.That(result.Reasoning).IsNotNull();
        await Assert.That(result.Reasoning.Effort).IsEqualTo(MeaiReasoningEffort.None);
    }

    // --- Anthropic BudgetTokens dispatch (old models) ---

    [Test]
    public async Task AnthropicBudget_Off_OmitsThinkingBlock()
    {
        ChatOptions result = (await GetOptionsAsync(ReasoningEffort.Off, "anthropic", "claude-sonnet-4-5")).Options;

        await Assert.That(result.AdditionalProperties).IsNull();
    }

    [Test]
    public async Task AnthropicBudget_Low_SetsThinkingBudget()
    {
        ChatOptions result = (await GetOptionsAsync(ReasoningEffort.Low, "anthropic", "claude-opus-4-5")).Options;

        await Assert.That(result.AdditionalProperties).IsNotNull();
        await Assert.That(result.AdditionalProperties.ContainsKey("thinking")).IsTrue();

        IDictionary<string, object>? thinking = result.AdditionalProperties["thinking"] as IDictionary<string, object>;
        await Assert.That(thinking).IsNotNull();
        await Assert.That(thinking["type"]).IsEqualTo("enabled");

        long budgetTokens = (long)thinking["budget_tokens"];
        await Assert.That(budgetTokens).IsGreaterThanOrEqualTo(1024);
    }

    [Test]
    public async Task AnthropicBudget_High_Uses75PercentBudget()
    {
        ChatOptions result = (await GetOptionsAsync(ReasoningEffort.High, "anthropic", "claude-haiku-4-5")).Options;

        IDictionary<string, object>? thinking = result.AdditionalProperties["thinking"] as IDictionary<string, object>;
        long budgetTokens = (long)thinking["budget_tokens"];

        await Assert.That(budgetTokens).IsEqualTo(12000);
    }

    [Test]
    public async Task AnthropicBudget_Low_Uses25PercentBudget()
    {
        ChatOptions result = (await GetOptionsAsync(ReasoningEffort.Low, "anthropic", "claude-opus-4-5")).Options;

        IDictionary<string, object>? thinking = result.AdditionalProperties["thinking"] as IDictionary<string, object>;
        long budgetTokens = (long)thinking["budget_tokens"];
        await Assert.That(budgetTokens).IsEqualTo(4000);
    }

    [Test]
    public async Task AnthropicBudget_BudgetNeverBelow1024()
    {
        ChatOptions options = new() { MaxOutputTokens = 3000 };

        ModelsDevReasoningEffortMatrix.BuildBudgetChatOptions(options, ReasoningEffort.Low);

        IDictionary<string, object>? thinking = options.AdditionalProperties["thinking"] as IDictionary<string, object>;
        long budgetTokens = (long)thinking["budget_tokens"];
        await Assert.That(budgetTokens).IsEqualTo(1024);
    }

    // --- Anthropic Effort dispatch (new models) ---

    [Test]
    public async Task AnthropicEffort_Low_SetsReasoningEffort()
    {
        ChatOptions result = (await GetOptionsAsync(ReasoningEffort.Low, "anthropic", "claude-sonnet-4.6")).Options;

        await Assert.That(result.AdditionalProperties).IsNotNull();
        await Assert.That(result.AdditionalProperties.ContainsKey("reasoning_effort")).IsTrue();
        await Assert.That(result.AdditionalProperties["reasoning_effort"]).IsEqualTo("low");
    }

    [Test]
    public async Task AnthropicEffort_Off_SetsOffReasoningEffort()
    {
        ChatOptions result = (await GetOptionsAsync(ReasoningEffort.Off, "anthropic", "claude-opus-4.6")).Options;

        await Assert.That(result.AdditionalProperties).IsNotNull();
        await Assert.That(result.AdditionalProperties.ContainsKey("reasoning_effort")).IsTrue();
        await Assert.That(result.AdditionalProperties["reasoning_effort"]).IsEqualTo("off");
    }

    [Test]
    public async Task AnthropicEffort_XHigh_SetsXhigh()
    {
        ChatOptions result = (await GetOptionsAsync(ReasoningEffort.XHigh, "anthropic", "claude-sonnet-5")).Options;

        await Assert.That(result.AdditionalProperties["reasoning_effort"]).IsEqualTo("xhigh");
    }

    // --- Anthropic Effort dispatch (compatible models) ---

    [Test]
    public async Task AnthropicEffort_Compat_ForwardsReasoningEffort()
    {
        ChatOptions result = (await GetOptionsAsync(ReasoningEffort.Medium, "anthropic", "claude-unknown-model")).Options;

        await Assert.That(result.AdditionalProperties).IsNotNull();
        await Assert.That(result.AdditionalProperties.ContainsKey("reasoning_effort")).IsTrue();
        await Assert.That(result.AdditionalProperties["reasoning_effort"]).IsEqualTo("medium");
    }

    [Test]
    public async Task AnthropicEffort_Compat_Off_SetsOffReasoningEffort()
    {
        ChatOptions result = (await GetOptionsAsync(ReasoningEffort.Off, "anthropic", "claude-unknown-model")).Options;

        await Assert.That(result.AdditionalProperties).IsNotNull();
        await Assert.That(result.AdditionalProperties.ContainsKey("reasoning_effort")).IsTrue();
        await Assert.That(result.AdditionalProperties["reasoning_effort"]).IsEqualTo("off");
    }

    // --- Qwen3 Toggle dispatch ---

    [Test]
    public async Task Toggle_Qwen3_EnableThinking()
    {
        ChatOptions result = (await GetOptionsAsync(ReasoningEffort.On, "ollama", "qwen3")).Options;

        await Assert.That(result.AdditionalProperties).IsNotNull();
        IDictionary<string, object>? kwargs = result.AdditionalProperties["chat_template_kwargs"] as IDictionary<string, object>;
        await Assert.That((bool)kwargs["enable_thinking"]).IsTrue();
    }

    [Test]
    public async Task Toggle_Qwen3_DisableThinking()
    {
        ChatOptions result = (await GetOptionsAsync(ReasoningEffort.Off, "ollama", "qwen3")).Options;

        IDictionary<string, object>? kwargs = result.AdditionalProperties["chat_template_kwargs"] as IDictionary<string, object>;
        await Assert.That((bool)kwargs["enable_thinking"]).IsFalse();
    }

    // --- MiniMax Toggle dispatch ---

    [Test]
    public async Task Toggle_MiniMax_On_SendsEnabled()
    {
        ChatOptions result = (await GetOptionsAsync(ReasoningEffort.On, "minimax", "minimax-m3")).Options;

        await Assert.That(result.AdditionalProperties).IsNotNull();
        await Assert.That(result.AdditionalProperties!["thinking"]).IsEqualTo("enabled");
    }

    [Test]
    public async Task Toggle_MiniMax_Off_SendsDisabled()
    {
        ChatOptions result = (await GetOptionsAsync(ReasoningEffort.Off, "minimax", "minimax-m3")).Options;

        await Assert.That(result.AdditionalProperties["thinking"]).IsEqualTo("disabled");
    }

    [Test]
    public async Task Toggle_MiniMax_Auto_SendsAdaptive()
    {
        ChatOptions result = (await GetOptionsAsync(ReasoningEffort.Auto, "minimax", "minimax-m3")).Options;

        await Assert.That(result.AdditionalProperties["thinking"]).IsEqualTo("adaptive");
    }

    // --- Deepseek V3 Toggle dispatch ---

    [Test]
    public async Task DeepseekV3_Off_SendsDisabled()
    {
        ChatOptions result = (await GetOptionsAsync(ReasoningEffort.Off, "deepseek", "deepseek-chat")).Options;

        await Assert.That(result.Reasoning).IsNull();
        await Assert.That(result.AdditionalProperties).IsNotNull();
        await Assert.That(result.AdditionalProperties["thinking"]).IsEqualTo("disabled");
    }

    // --- Deepseek V3.1 Effort dispatch ---

    [Test]
    public async Task DeepseekV31_On_SetsReasoning()
    {
        ChatOptions result = (await GetOptionsAsync(ReasoningEffort.On, "deepseek", "deepseek-v3.1")).Options;

        await Assert.That(result.Reasoning).IsNotNull();
        await Assert.That(result.Reasoning.Effort).IsEqualTo(MeaiReasoningEffort.Medium);
    }

    [Test]
    public async Task DeepseekV31_Off_SetsEffortNone()
    {
        ChatOptions result = (await GetOptionsAsync(ReasoningEffort.Off, "deepseek", "deepseek-v3.1")).Options;

        await Assert.That(result.Reasoning).IsNotNull();
        await Assert.That(result.Reasoning.Effort).IsEqualTo(MeaiReasoningEffort.None);
    }

    // --- Deepseek V4 Effort dispatch ---

    [Test]
    public async Task DeepseekV4_DelegatesToOpenAiEffort()
    {
        ChatOptions v4 = (await GetOptionsAsync(ReasoningEffort.High, "deepseek", "deepseek-v4")).Options;
        ChatOptions openai = (await GetOptionsAsync(ReasoningEffort.High, "openai", "gpt-4o")).Options;

        await Assert.That(v4.Reasoning).IsNotNull();
        await Assert.That(v4.Reasoning.Effort).IsEqualTo(openai.Reasoning!.Effort);
    }

    // --- Unknown fallback (null reasoning type) ---

    [Test]
    public async Task Unknown_NoReasoningOptions()
    {
        ReasoningOptionsResult response = await GetOptionsAsync(ReasoningEffort.Auto, "unknown", "unknown-model");
        ChatOptions result = response.Options;

        await Assert.That(response.Status).IsEqualTo(CacheStatus.Fresh);
        await Assert.That(result.Reasoning).IsNull();
        await Assert.That(result.AdditionalProperties).IsNull();
    }

    // --- MaxOutputTokens defaults ---

    [Test]
    public async Task ReasoningUsed_SetsHigherMaxTokens()
    {
        ChatOptions result = (await GetOptionsAsync(ReasoningEffort.High, "openai", "gpt-4o")).Options;

        await Assert.That(result.MaxOutputTokens).IsEqualTo(16_000);
    }

    [Test]
    public async Task ReasoningNotUsed_SetsLowerMaxTokens()
    {
        ChatOptions result = (await GetOptionsAsync(ReasoningEffort.Off, "openai", "gpt-4o")).Options;

        await Assert.That(result.MaxOutputTokens).IsEqualTo(8_000);
    }
}
