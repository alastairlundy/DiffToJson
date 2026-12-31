using DiffToJsonLib.Reasoning;
using Microsoft.Extensions.AI;
using ReasoningEffort = DiffToJsonLib.Reasoning.ReasoningEffort;

namespace DiffToJsonCli.Tests;

/// <summary>
/// Test fake for <see cref="IReasoningEffortMatrix"/> with configurable options,
/// cache status, and supported effort values, plus call order tracking.
/// </summary>
internal sealed class FakeReasoningEffortMatrix : IReasoningEffortMatrix
{
    public IReadOnlySet<ReasoningEffort> Supported { get; set; } =
        new HashSet<ReasoningEffort> { ReasoningEffort.Auto };

    public ChatOptions Options { get; set; } = new();

    public CacheStatus Status { get; set; } = CacheStatus.Fresh;

    public int GetChatOptionsCallCount { get; private set; }

    public int GetSupportedReasoningValuesCallCount { get; private set; }

    public int TotalCallCount => GetChatOptionsCallCount + GetSupportedReasoningValuesCallCount;

    public List<string> CallOrder { get; } = new();

    public ReasoningEffort? CapturedEffort { get; private set; }

    public string? CapturedProvider { get; private set; }

    public string? CapturedChatOptionsModel { get; private set; }

    public string? CapturedSupportedValuesModel { get; private set; }

    public Task<ReasoningOptionsResult> GetChatOptionsAsync(
        ReasoningEffort reasoningEffort,
        string provider,
        string model,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        GetChatOptionsCallCount++;
        CallOrder.Add(nameof(GetChatOptionsAsync));
        CapturedEffort = reasoningEffort;
        CapturedProvider = provider;
        CapturedChatOptionsModel = model;
        return Task.FromResult(new ReasoningOptionsResult(Options, Status));
    }

    public Task<IReadOnlySet<ReasoningEffort>> GetSupportedReasoningValuesAsync(
        string model,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        GetSupportedReasoningValuesCallCount++;
        CallOrder.Add(nameof(GetSupportedReasoningValuesAsync));
        CapturedSupportedValuesModel = model;
        return Task.FromResult(Supported);
    }
}
