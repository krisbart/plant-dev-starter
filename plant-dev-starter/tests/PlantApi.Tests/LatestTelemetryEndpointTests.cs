using System.Net.Http.Json;
using static PlantApi.Tests.PlantApiFactory;

namespace PlantApi.Tests;

public sealed class LatestTelemetryEndpointTests
{
    private static readonly DateTimeOffset T0 = new(2026, 1, 1, 8, 0, 0, TimeSpan.Zero);

    private static IEnumerable<TelemetryReading> Readings(int count) =>
        Enumerable.Range(0, count).Select(i => Reading($"m-{i % 3}", T0.AddSeconds(i), parts: i));

    private static async Task<List<TelemetryReading>> GetLatestAsync(PlantApiFactory factory, string query = "")
    {
        var client = factory.CreateClient();
        var readings = await client.GetFromJsonAsync<List<TelemetryReading>>(
            "/api/telemetry/latest" + query, TestContext.Current.CancellationToken);
        Assert.NotNull(readings);
        return readings;
    }

    [Fact]
    public async Task Returns_empty_list_when_there_is_no_telemetry()
    {
        await using var factory = new PlantApiFactory();

        Assert.Empty(await GetLatestAsync(factory));
    }

    [Fact]
    public async Task Returns_newest_50_readings_by_default_newest_first()
    {
        await using var factory = new PlantApiFactory();
        await factory.SeedAsync(Readings(60));

        var readings = await GetLatestAsync(factory);

        Assert.Equal(50, readings.Count);
        Assert.Equal(T0.AddSeconds(59), readings[0].Timestamp);
        Assert.Equal(T0.AddSeconds(10), readings[^1].Timestamp);
        Assert.Equal(readings.OrderByDescending(r => r.Timestamp).Select(r => r.Id), readings.Select(r => r.Id));
    }

    [Fact]
    public async Task Take_limits_the_number_of_readings()
    {
        await using var factory = new PlantApiFactory();
        await factory.SeedAsync(Readings(10));

        var readings = await GetLatestAsync(factory, "?take=3");

        Assert.Equal([9, 8, 7], readings.Select(r => r.PartsProduced));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(-5, 1)]
    [InlineData(10_000, 500)]
    public async Task Take_is_clamped_between_1_and_500(int take, int expectedCount)
    {
        await using var factory = new PlantApiFactory();
        await factory.SeedAsync(Readings(510));

        var readings = await GetLatestAsync(factory, $"?take={take}");

        Assert.Equal(expectedCount, readings.Count);
        Assert.Equal(T0.AddSeconds(509), readings[0].Timestamp);
    }
}
