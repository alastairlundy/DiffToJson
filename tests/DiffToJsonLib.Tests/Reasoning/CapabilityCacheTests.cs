using System.IO.Abstractions.TestingHelpers;
using System.Text;
using DiffToJsonLib.Reasoning;
using ReasoningEffort = DiffToJsonLib.Reasoning.ReasoningEffort;

namespace DiffToJsonLib.Tests.Reasoning;

public class CapabilityCacheTests
{
    private static readonly byte[] FixtureBytes = ReasoningFixtures.CreateCatalogJson(
        new CatalogProvider("test-provider",
        [
            new CatalogModel("some-model", true, "effort", ["low", "high"])
        ]));

    private static ReasoningFixture CreateFixture(IFetcher fetcher)
    {
        MockFileSystem fileSystem = new();
        return ReasoningFixtures.CreateFixture(fileSystem, fetcher);
    }

    private static Task<ReasoningOptionsResult> GetResultAsync(IReasoningEffortMatrix matrix) =>
        matrix.GetChatOptionsAsync(ReasoningEffort.Auto, "test-provider", "some-model");

    [Test]
    public async Task FreshCache_WithinTtl_ReturnsFresh()
    {
        ThrowingFetcher fetcher = new();
        ReasoningFixture fixture = CreateFixture(fetcher);
        fixture.SeedCache(FixtureBytes, DateTimeOffset.UtcNow);

        ReasoningOptionsResult result = await GetResultAsync(fixture.Matrix);

        await Assert.That(result.Status).IsEqualTo(CacheStatus.Fresh);
        await Assert.That(fetcher.CallCount).IsEqualTo(0);
        IReadOnlySet<ReasoningEffort> values = await fixture.Matrix.GetSupportedReasoningValuesAsync("some-model");
        await Assert.That(values.Count).IsEqualTo(3);
    }

    [Test]
    public async Task DiskCacheHit_StoresFetchTimeInMemory_ExpiresAfterDiskTtl()
    {
        StubFetcher fetcher = new(FixtureBytes);
        DateTimeOffset baseTime = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
        MutableTimeProvider timeProvider = new(baseTime);
        ReasoningFixture fixture = ReasoningFixtures.CreateFixture(new MockFileSystem(), fetcher, timeProvider);
        fixture.SeedCache(FixtureBytes, baseTime.AddHours(-23));

        ReasoningOptionsResult first = await GetResultAsync(fixture.Matrix);
        await Assert.That(first.Status).IsEqualTo(CacheStatus.Fresh);
        await Assert.That(fetcher.CallCount).IsEqualTo(0);

        timeProvider.Advance(TimeSpan.FromHours(2));

        ReasoningOptionsResult second = await GetResultAsync(fixture.Matrix);
        await Assert.That(second.Status).IsEqualTo(CacheStatus.Fresh);
        await Assert.That(fetcher.CallCount).IsEqualTo(1);
    }

    [Test]
    public async Task ExpiredCache_ReFetches_ReturnsFresh()
    {
        StubFetcher fetcher = new(FixtureBytes);
        ReasoningFixture fixture = CreateFixture(fetcher);
        fixture.SeedCache(FixtureBytes, DateTimeOffset.UtcNow.AddHours(-25));

        ReasoningOptionsResult result = await GetResultAsync(fixture.Matrix);

        await Assert.That(result.Status).IsEqualTo(CacheStatus.Fresh);
        await Assert.That(fetcher.CallCount).IsEqualTo(1);
    }

    [Test]
    public async Task NoCache_FetchSucceeds_ReturnsFresh()
    {
        StubFetcher fetcher = new(FixtureBytes);
        ReasoningFixture fixture = CreateFixture(fetcher);

        ReasoningOptionsResult result = await GetResultAsync(fixture.Matrix);

        await Assert.That(result.Status).IsEqualTo(CacheStatus.Fresh);
        await Assert.That(fetcher.CallCount).IsEqualTo(1);
        IReadOnlySet<ReasoningEffort> values = await fixture.Matrix.GetSupportedReasoningValuesAsync("some-model");
        await Assert.That(values.Count).IsEqualTo(3);
    }

    [Test]
    public async Task FirstRun_CacheDirectoryMissing_CreatedAndCacheWritten()
    {
        StubFetcher fetcher = new(FixtureBytes);
        ReasoningFixture fixture = CreateFixture(fetcher);

        ReasoningOptionsResult result = await GetResultAsync(fixture.Matrix);

        await Assert.That(result.Status).IsEqualTo(CacheStatus.Fresh);
        await Assert.That(fetcher.CallCount).IsEqualTo(1);
        await Assert.That(fixture.FileSystem.Directory.Exists(ReasoningFixtures.DefaultCacheDirectory)).IsTrue();
        await Assert.That(fixture.FileSystem.File.Exists(ReasoningFixtures.ApiJsonPath)).IsTrue();
        await Assert.That(fixture.FileSystem.File.Exists(ReasoningFixtures.TimestampPath)).IsTrue();
    }

    [Test]
    public async Task StaleCache_FetchFails_ReturnsStale()
    {
        ThrowingFetcher fetcher = new();
        ReasoningFixture fixture = CreateFixture(fetcher);
        fixture.SeedCache(FixtureBytes, DateTimeOffset.UtcNow.AddHours(-48));

        ReasoningOptionsResult result = await GetResultAsync(fixture.Matrix);

        await Assert.That(result.Status).IsEqualTo(CacheStatus.Stale);
        await Assert.That(fetcher.CallCount).IsEqualTo(1);
        IReadOnlySet<ReasoningEffort> values = await fixture.Matrix.GetSupportedReasoningValuesAsync("some-model");
        await Assert.That(values.Count).IsEqualTo(3);
    }

    [Test]
    public async Task EmptyCache_FetchFails_ReturnsUnavailable()
    {
        ThrowingFetcher fetcher = new();
        ReasoningFixture fixture = CreateFixture(fetcher);

        ReasoningOptionsResult result = await GetResultAsync(fixture.Matrix);

        await Assert.That(result.Status).IsEqualTo(CacheStatus.Unavailable);
        await Assert.That(fetcher.CallCount).IsEqualTo(1);
        await Assert.That(result.Options.Reasoning).IsNull();
        await Assert.That(result.Options.AdditionalProperties).IsNull();
    }

    [Test]
    public async Task CorruptCache_FetchFails_ReturnsUnavailable()
    {
        ThrowingFetcher fetcher = new();
        ReasoningFixture fixture = CreateFixture(fetcher);
        fixture.SeedCache(Encoding.UTF8.GetBytes("not valid json"), DateTimeOffset.UtcNow.AddHours(-48));

        ReasoningOptionsResult result = await GetResultAsync(fixture.Matrix);

        await Assert.That(result.Status).IsEqualTo(CacheStatus.Unavailable);
        await Assert.That(fetcher.CallCount).IsEqualTo(1);
        await Assert.That(result.Options.Reasoning).IsNull();
        await Assert.That(result.Options.AdditionalProperties).IsNull();
    }

    [Test]
    public async Task StaleCache_FetchSucceeds_UpdatesCache()
    {
        StubFetcher fetcher = new(FixtureBytes);
        ReasoningFixture fixture = CreateFixture(fetcher);
        fixture.SeedCache(FixtureBytes, DateTimeOffset.UtcNow.AddHours(-25));

        ReasoningOptionsResult result = await GetResultAsync(fixture.Matrix);

        await Assert.That(result.Status).IsEqualTo(CacheStatus.Fresh);
        await Assert.That(fetcher.CallCount).IsEqualTo(1);

        string timestampContent = await fixture.FileSystem.File.ReadAllTextAsync(ReasoningFixtures.TimestampPath, CancellationToken.None);
        await Assert.That(DateTimeOffset.TryParse(timestampContent, out DateTimeOffset timestamp)).IsTrue();
        await Assert.That(timestamp).IsGreaterThanOrEqualTo(DateTimeOffset.UtcNow.AddMinutes(-1));
        byte[] cachedBytes = fixture.FileSystem.File.ReadAllBytes(ReasoningFixtures.ApiJsonPath);
        await Assert.That(cachedBytes).IsEquivalentTo(FixtureBytes);
    }
}
