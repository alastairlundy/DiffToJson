/*
    Copyright 2026 Alastair Lundy

   Licensed under the Apache License, Version 2.0 (the "License");
   you may not use this file except in compliance with the License.
   You may obtain a copy of the License at

       http://www.apache.org/licenses/LICENSE-2.0

   Unless required by applicable law or agreed to in writing, software
   distributed under the License is distributed on an "AS IS" BASIS,
   WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
   See the License for the specific language governing permissions and
   limitations under the License.
 */

using System.Collections.Frozen;
using Microsoft.Extensions.AI;
using ModelsDotDevSharp;
using MeAiReasoningEffort = Microsoft.Extensions.AI.ReasoningEffort;

namespace DiffToJsonLib.Reasoning;

internal sealed class ModelsDevReasoningEffortMatrix : IReasoningEffortMatrix
{
    private static readonly HashSet<ReasoningEffort> AutoOnlySet =
    [
        ReasoningEffort.Auto
    ];

    private static readonly HashSet<ReasoningEffort> ToggleSet =
    [
        ReasoningEffort.Auto, ReasoningEffort.On, ReasoningEffort.Off,
    ];

    // BudgetTokens carries no values list, so the catalog-derived set is {Auto,On,Off,Low}.
    // BuildBudgetChatOptions retains Medium/High fractions for forward compatibility, but
    // validation restricts pure BudgetTokens models to this set.
    private static readonly HashSet<ReasoningEffort> BudgetSet =
    [
        ReasoningEffort.Auto, ReasoningEffort.On, ReasoningEffort.Off,
        ReasoningEffort.Low
    ];

    private static readonly HashSet<string> AutoExceptions = new(StringComparer.OrdinalIgnoreCase)
    {
        "minimax-m1",
        "minimax-m2",
        "minimax-m2.5",
        "minimax-m3",
        "deepseek-chat"
    };

    // Allocation-free case-insensitive effort-name lookup; avoids the per-call
    // ToLowerInvariant switch expression in ParseEffortValue.
    private static readonly FrozenDictionary<string, ReasoningEffort> EffortNameMap =
        new Dictionary<string, ReasoningEffort>(StringComparer.OrdinalIgnoreCase)
        {
            ["on"] = ReasoningEffort.On,
            ["off"] = ReasoningEffort.Off,
            ["low"] = ReasoningEffort.Low,
            ["medium"] = ReasoningEffort.Medium,
            ["high"] = ReasoningEffort.High,
            ["xhigh"] = ReasoningEffort.XHigh,
            ["max"] = ReasoningEffort.Max
        }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    private readonly CapabilityCache _cache;

    // Latest catalog snapshot captured from the capability cache. Reused while the cache
    // keeps returning the same in-memory result, and replaced once the cache TTL expires.
    private volatile CatalogSnapshot? _loaded;

    internal ModelsDevReasoningEffortMatrix(CapabilityCache cache)
    {
        _cache = cache;
    }

    public async Task<IReadOnlySet<ReasoningEffort>> GetSupportedReasoningValuesAsync(
        string model, CancellationToken cancellationToken = default)
    {
        CatalogSnapshot snapshot = await EnsureCatalogLoadedAsync(cancellationToken).ConfigureAwait(false);
        return GetSupportedReasoningValues(model, snapshot);
    }

    public async Task<ReasoningOptionsResult> GetChatOptionsAsync(
        ReasoningEffort reasoningEffort,
        string provider,
        string model,
        CancellationToken cancellationToken = default)
    {
        CatalogSnapshot snapshot = await EnsureCatalogLoadedAsync(cancellationToken).ConfigureAwait(false);
        ChatOptions options = BuildChatOptions(reasoningEffort, provider, model, snapshot);
        return new ReasoningOptionsResult(options, snapshot.Status);
    }

    private async Task<CatalogSnapshot> EnsureCatalogLoadedAsync(CancellationToken cancellationToken)
    {
        CapabilityCacheResult result = await _cache.GetProviderInfosAsync(cancellationToken).ConfigureAwait(false);

        CatalogSnapshot? loaded = _loaded;
        if (loaded is not null && loaded.IsFor(result))
            return loaded;

        CatalogSnapshot captured = new(result);
        _loaded = captured;
        return captured;
    }

    private static IReadOnlySet<ReasoningEffort> GetSupportedReasoningValues(string model, CatalogSnapshot snapshot)
    {
        AIModelInfo? modelInfo = FindModel(model, provider: "", snapshot);
        return modelInfo is null ? AutoOnlySet : DeriveSupportedValues(modelInfo);
    }

    private static ChatOptions BuildChatOptions(
        ReasoningEffort reasoningEffort, string provider, string model, CatalogSnapshot snapshot)
    {
        ChatOptions options = new();

        bool reasoningUsed = reasoningEffort switch
        {
            ReasoningEffort.Auto => ProducesReasoningOnAuto(model, snapshot),
            ReasoningEffort.Off => false,
            _ => true
        };
        int defaultMaxTokens = reasoningUsed ? 16_000 : 8_000;
        options.MaxOutputTokens ??= defaultMaxTokens;

        AIModelReasoningOptionType? reasoningType = GetReasoningType(model, provider, snapshot);

        switch (reasoningType)
        {
            case AIModelReasoningOptionType.Toggle:
                BuildToggleChatOptions(options, reasoningEffort, provider);
                break;
            case AIModelReasoningOptionType.BudgetTokens:
                BuildBudgetChatOptions(options, reasoningEffort);
                break;
            case AIModelReasoningOptionType.Effort:
                BuildEffortChatOptions(options, reasoningEffort, provider);
                break;
            // ReSharper disable once RedundantEmptySwitchSection
            default:
                break;
        }

        return options;
    }

    private static bool ProducesReasoningOnAuto(string model, CatalogSnapshot snapshot)
    {
        if (string.IsNullOrWhiteSpace(model))
            return false;

        string normalizedForExceptionCheck = ModelIdNormalizer.ResolveModelId(model, availableVariants: null)?.Trim()
                                             ?? model.Trim();
        if (AutoExceptions.Contains(normalizedForExceptionCheck))
            return false;

        AIModelInfo? modelInfo = FindModel(model, provider: "", snapshot);
        return modelInfo?.SupportsReasoning == true;
    }

    private static AIModelReasoningOptionType? GetReasoningType(
        string model, string provider, CatalogSnapshot snapshot)
    {
        AIModelInfo? modelInfo = FindModel(model, provider, snapshot);
        if (modelInfo is null || modelInfo.ReasoningOptions is null || modelInfo.ReasoningOptions.Length == 0)
            return null;

        return modelInfo.ReasoningOptions[0].Type;
    }

    private static AIModelInfo? FindModel(string model, string provider, CatalogSnapshot snapshot)
    {
        if (string.IsNullOrWhiteSpace(model))
            return null;

        AIProviderInfo[] providers = snapshot.Providers;

        // Translate size suffixes (qwen3.5:9b -> qwen3.5-9b) only when the dash
        // variant exists in the catalog; otherwise use the stripped id. The variant
        // index is built once per snapshot and reused across calls.
        HashSet<string> variants = snapshot.GetVariants();

        string normalizedModel = ModelIdNormalizer.ResolveModelId(model, variants)
                                 ?? ModelIdNormalizer.ResolveModelId(model, availableVariants: null)
                                 ?? model.Trim();

        if (string.IsNullOrWhiteSpace(provider))
            return FindModelAcrossProviders(providers, normalizedModel);

        if (!ModelsDevProviderMap.TryGetProviderId(provider, out string? modelsDevProviderId))
            return FindModelAcrossProviders(providers, normalizedModel);

        AIProviderInfo? providerInfo = Array.Find(providers, p =>
            string.Equals(p.Id, modelsDevProviderId, StringComparison.OrdinalIgnoreCase));

        return FindModelInProvider(providerInfo, normalizedModel);
    }

    private static AIModelInfo? FindModelAcrossProviders(AIProviderInfo[] providers, string normalizedModel)
    {
        foreach (AIProviderInfo providerInfo in providers)
        {
            AIModelInfo? found = FindModelInProvider(providerInfo, normalizedModel);
            if (found is not null)
                return found;
        }

        return null;
    }

    private static AIModelInfo? FindModelInProvider(AIProviderInfo? providerInfo, string normalizedModel)
    {
        if (providerInfo?.Models is null)
            return null;

        foreach (AIModelInfo modelInfo in providerInfo.Models)
        {
            if (string.Equals(modelInfo.Id, normalizedModel, StringComparison.OrdinalIgnoreCase))
                return modelInfo;
        }

        return null;
    }

    private static IReadOnlySet<ReasoningEffort> DeriveSupportedValues(AIModelInfo modelInfo)
    {
        if (modelInfo.ReasoningOptions is null || modelInfo.ReasoningOptions.Length == 0)
            return AutoOnlySet;

        AIModelReasoningOption option = modelInfo.ReasoningOptions[0];

        return option.Type switch
        {
            AIModelReasoningOptionType.Effort => MapEffortValues(option.Values),
            AIModelReasoningOptionType.Toggle => ToggleSet,
            AIModelReasoningOptionType.BudgetTokens => BudgetSet,
            _ => AutoOnlySet
        };
    }

    private static IReadOnlySet<ReasoningEffort> MapEffortValues(IReadOnlyList<string>? values)
    {
        if (values is null || values.Count == 0)
            return AutoOnlySet;

        HashSet<ReasoningEffort> result = [ReasoningEffort.Auto];

        foreach (string value in values)
        {
            ReasoningEffort? effort = ParseEffortValue(value);
            if (effort.HasValue)
                result.Add(effort.Value);
        }

        return result;
    }

    private static ReasoningEffort? ParseEffortValue(string value)
    {
        return EffortNameMap.TryGetValue(value, out ReasoningEffort effort) ? effort : null;
    }

    private static void BuildEffortChatOptions(ChatOptions options, ReasoningEffort effort, string provider)
    {
        string canonical = ModelsDevProviderMap.Normalize(provider);
        if (string.Equals(canonical, "anthropic", StringComparison.OrdinalIgnoreCase))
        {
            BuildAnthropicEffortChatOptions(options, effort);
        }
        else
        {
            BuildOpenAiStyleEffortChatOptions(options, effort);
        }
    }

    private static void BuildOpenAiStyleEffortChatOptions(ChatOptions options, ReasoningEffort effort)
    {
        MeAiReasoningEffort meaiEffort = effort switch
        {
            ReasoningEffort.Auto or ReasoningEffort.On => MeAiReasoningEffort.Medium,
            ReasoningEffort.Off => MeAiReasoningEffort.None,
            ReasoningEffort.Low => MeAiReasoningEffort.Low,
            ReasoningEffort.Medium => MeAiReasoningEffort.Medium,
            ReasoningEffort.High => MeAiReasoningEffort.High,
            ReasoningEffort.XHigh or ReasoningEffort.Max => MeAiReasoningEffort.ExtraHigh,
            _ => throw new ArgumentException("Invalid effort type", nameof(effort)),
        };

        options.Reasoning = new ReasoningOptions { Effort = meaiEffort };
    }

    private static void BuildAnthropicEffortChatOptions(ChatOptions options, ReasoningEffort effort)
    {
        string? value = effort switch
        {
            ReasoningEffort.Auto => null,
            ReasoningEffort.On => null,
            ReasoningEffort.Off => "off",
            ReasoningEffort.Low => "low",
            ReasoningEffort.Medium => "medium",
            ReasoningEffort.High => "high",
            ReasoningEffort.XHigh => "xhigh",
            ReasoningEffort.Max => "max",
            _ => null
        };

        if (value is not null)
        {
            options.AdditionalProperties ??= new AdditionalPropertiesDictionary();
            options.AdditionalProperties["reasoning_effort"] = value;
        }
    }

    internal static void BuildBudgetChatOptions(ChatOptions options, ReasoningEffort effort)
    {
        if (effort == ReasoningEffort.Off)
        {
            return;
        }

        long maxTokens = options.MaxOutputTokens ?? 8192;

        double fraction = effort switch
        {
            ReasoningEffort.Auto => 0.50,
            ReasoningEffort.On => 0.50,
            ReasoningEffort.Low => 0.25,
            ReasoningEffort.Medium => 0.50,
            ReasoningEffort.High => 0.75,
            _ => 0.50
        };

        long budgetTokens = Math.Max((long)Math.Floor(maxTokens * fraction), 1024);

        options.AdditionalProperties ??= new AdditionalPropertiesDictionary();
        options.AdditionalProperties["thinking"] = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["type"] = "enabled",
            ["budget_tokens"] = budgetTokens,
        };
    }

    private static void BuildToggleChatOptions(ChatOptions options, ReasoningEffort effort, string provider)
    {
        // Ollama/Qwen3 uses chat_template_kwargs; MiniMax, DeepSeek, Anthropic,
        // OpenAI, and OpenRouter use the MiniMax-style thinking string.
        string canonical = ModelsDevProviderMap.Normalize(provider);
        if (string.Equals(canonical, "ollama-cloud", StringComparison.OrdinalIgnoreCase))
        {
            BuildQwen3ToggleChatOptions(options, effort);
        }
        else if (string.Equals(canonical, "minimax", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(canonical, "deepseek", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(canonical, "anthropic", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(canonical, "openai", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(canonical, "openrouter", StringComparison.OrdinalIgnoreCase))
        {
            BuildMiniMaxToggleChatOptions(options, effort);
        }
        else
        {
            string thinkingType = effort switch
            {
                ReasoningEffort.Off => "false",
                // ReSharper disable once RedundantSwitchExpressionArms
                ReasoningEffort.Auto => "true",
                _ => "true",
            };

            options.AdditionalProperties ??= new AdditionalPropertiesDictionary();
            options.AdditionalProperties["thinking"] = thinkingType;
        }
    }

    private static void BuildQwen3ToggleChatOptions(ChatOptions options, ReasoningEffort effort)
    {
        bool enableThinking = effort switch
        {
            ReasoningEffort.Off => false,
            _ => true,
        };

        options.AdditionalProperties ??= new AdditionalPropertiesDictionary();
        options.AdditionalProperties["chat_template_kwargs"] = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["enable_thinking"] = enableThinking,
        };
    }

    private static void BuildMiniMaxToggleChatOptions(ChatOptions options, ReasoningEffort effort)
    {
        string thinkingType = effort switch
        {
            ReasoningEffort.Off => "disabled",
            ReasoningEffort.Auto => "adaptive",
            _ => "enabled",
        };

        options.AdditionalProperties ??= new AdditionalPropertiesDictionary();
        options.AdditionalProperties["thinking"] = thinkingType;
    }

    /// <summary>
    /// Each snapshot holds one loaded catalog and its status. The snapshot builds
    /// its model-variant index on first use and reuses it; concurrent first callers
    /// may build the same index twice.
    /// </summary>
    private sealed class CatalogSnapshot(CapabilityCacheResult result)
    {
        private readonly CapabilityCacheResult _result = result;
        private volatile HashSet<string>? _variants;

        public AIProviderInfo[] Providers { get; } = result.Providers ?? [];

        public CacheStatus Status { get; } = result.Status;

        public bool IsFor(CapabilityCacheResult candidate) => ReferenceEquals(_result, candidate);

        public HashSet<string> GetVariants()
        {
            HashSet<string>? variants = _variants;
            if (variants is not null)
                return variants;

            HashSet<string> built = BuildVariants(Providers);
            _variants = built;
            return built;
        }

        private static HashSet<string> BuildVariants(AIProviderInfo[] providers)
        {
            HashSet<string> variants = new(StringComparer.OrdinalIgnoreCase);
            foreach (AIProviderInfo catalogProvider in providers)
            {
                if (catalogProvider.Models.Length == 0)
                    continue;

                foreach (AIModelInfo candidate in catalogProvider.Models)
                {
                    if (!string.IsNullOrWhiteSpace(candidate.Id))
                        variants.Add(candidate.Id);
                }
            }

            return variants;
        }
    }
}
