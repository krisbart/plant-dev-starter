using System.Net;
using System.Net.Http.Json;
using static PlantApi.Tests.PlantApiFactory;

namespace PlantApi.Tests;

public sealed class MachinesEndpointTests
{
    private static readonly DateTimeOffset T0 = new(2026, 1, 1, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Returns_empty_list_when_there_is_no_telemetry()
    {
        await using var factory = new PlantApiFactory();
        var client = factory.CreateClient();

        var response = await client.GetAsync("/api/machines", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var machines = await response.Content.ReadFromJsonAsync<List<MachineSummary>>(
            TestContext.Current.CancellationToken);
        Assert.NotNull(machines);
        Assert.Empty(machines);
    }

    [Fact]
    public async Task Groups_readings_per_machine_ordered_by_machine_id()
    {
        await using var factory = new PlantApiFactory();
        await factory.SeedAsync(
        [
            Reading("press-02", T0),
            Reading("cnc-01", T0.AddMinutes(1)),
            Reading("press-02", T0.AddMinutes(5)),
            Reading("cnc-01", T0.AddMinutes(3)),
            Reading("press-02", T0.AddMinutes(2)),
        ]);
        var client = factory.CreateClient();

        var machines = await client.GetFromJsonAsync<List<MachineSummary>>(
            "/api/machines", TestContext.Current.CancellationToken);

        Assert.Equal(
            [
                new MachineSummary("cnc-01", 2, T0.AddMinutes(3)),
                new MachineSummary("press-02", 3, T0.AddMinutes(5)),
            ],
            machines);
    }
}
