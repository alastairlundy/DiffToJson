using System.IO.Abstractions;
using System.IO.Abstractions.TestingHelpers;
using System.Text;
using System.Text.Json;
using DiffToJsonLib.Reasoning;
using Microsoft.Extensions.DependencyInjection;

namespace DiffToJsonLib.Tests.Reasoning;

internal sealed record CatalogModel(
    string Id,
    bool SupportsReasoning = true,
    string? ReasoningType = null,
    IReadOnlyList<string>? Values = null);

internal sealed record CatalogProvider(string Id, IReadOnlyList<CatalogModel> Models);

internal sealed record ReasoningFixture(
    IReasoningEffortMatrix Matrix,
    MockFileSystem FileSystem,
    IFetcher Fetcher)
{
    public void SeedCache(byte[] payload, DateTimeOffset fetchedAt)
    {
        FileSystem.Directory.CreateDirectory(ReasoningFixtures.DefaultCacheDirectory);
        FileSystem.File.WriteAllBytes(ReasoningFixtures.ApiJsonPath, payload);
        FileSystem.File.WriteAllText(ReasoningFixtures.TimestampPath, fetchedAt.ToString("O"));
    }
}

internal static class ReasoningFixtures
{
    public static string DefaultCacheDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "difftojson",
        "capability-cache");

    public static string ApiJsonPath => Path.Combine(DefaultCacheDirectory, "api.json");

    public static string TimestampPath => Path.Combine(DefaultCacheDirectory, "api-fetched.txt");

    public static byte[] CreateCatalogJson(params CatalogProvider[] providers)
    {
        Dictionary<string, object> root = providers.ToDictionary(
            provider => provider.Id,
            provider => (object)new
            {
                id = provider.Id,
                models = provider.Models.ToDictionary(
                    model => model.Id,
                    model => new
                    {
                        id = model.Id,
                        reasoning = model.SupportsReasoning,
                        reasoning_options = model.ReasoningType is null
                            ? null
                            : new object[]
                            {
                                new { type = ToReasoningOptionType(model.ReasoningType), values = model.Values }
                            }
                    })
            });

        return Encoding.UTF8.GetBytes(JsonSerializer.Serialize(root));
    }

    private static int ToReasoningOptionType(string type) => type switch
    {
        "toggle" => 0,
        "budget_tokens" => 1,
        "effort" => 2,
        _ => throw new ArgumentException($"Unknown reasoning option type: {type}", nameof(type))
    };

    public static ReasoningFixture CreateFixture(byte[] catalogJson) =>
        CreateFixture(new MockFileSystem(), new StubFetcher(catalogJson));

    public static ReasoningFixture CreateFixture(
        MockFileSystem fileSystem, IFetcher fetcher, TimeProvider? timeProvider = null)
    {
        ServiceCollection services = new();
        services.AddSingleton<IFileSystem>(fileSystem);
        services.AddSingleton<IFetcher>(fetcher);
        if (timeProvider is not null)
            services.AddSingleton<TimeProvider>(timeProvider);
        services.AddDiffToJson();

        IReasoningEffortMatrix matrix = services.BuildServiceProvider()
            .GetRequiredService<IReasoningEffortMatrix>();

        return new ReasoningFixture(matrix, fileSystem, fetcher);
    }
}

internal sealed class StubFetcher(byte[] payload) : IFetcher
{
    public byte[] Payload { get; set; } = payload;

    public int CallCount { get; private set; }

    public Task<byte[]> FetchApiJsonAsync(CancellationToken cancellationToken = default)
    {
        CallCount++;
        return Task.FromResult(Payload);
    }
}

internal sealed class FlakyFetcher(byte[] payload) : IFetcher
{
    public bool Fail { get; set; } = true;

    public int CallCount { get; private set; }

    public Task<byte[]> FetchApiJsonAsync(CancellationToken cancellationToken = default)
    {
        CallCount++;
        if (Fail)
            throw new HttpRequestException("Network unavailable");

        return Task.FromResult(payload);
    }
}

internal sealed class MutableTimeProvider(DateTimeOffset utcNow) : TimeProvider
{
    private DateTimeOffset _utcNow = utcNow;

    public override DateTimeOffset GetUtcNow() => _utcNow;

    public void Advance(TimeSpan duration) => _utcNow += duration;
}

internal sealed class ThrowingFetcher : IFetcher
{
    public int CallCount { get; private set; }

    public Task<byte[]> FetchApiJsonAsync(CancellationToken cancellationToken = default)
    {
        CallCount++;
        throw new HttpRequestException("Network unavailable");
    }
}
