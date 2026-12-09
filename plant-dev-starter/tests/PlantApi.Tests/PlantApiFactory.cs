using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace PlantApi.Tests;

/// <summary>
/// Hosts the real API in memory, with SQL Server swapped for an EF Core InMemory database
/// (unique per factory) and the MQTT ingestion service removed.
/// </summary>
public sealed class PlantApiFactory : WebApplicationFactory<Program>
{
    private readonly string _databaseName = $"plant-tests-{Guid.NewGuid()}";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureLogging(logging => logging.ClearProviders());

        // Program.cs requires this setting at startup; the value is never used because the
        // SQL Server registration is replaced below.
        builder.UseSetting("ConnectionStrings:Plant", "Server=unused-in-tests");

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<DbContextOptions<PlantDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<PlantDbContext>>();
            services.AddDbContext<PlantDbContext>(o => o.UseInMemoryDatabase(_databaseName));

            var ingestion = services
                .Where(d => d.ServiceType == typeof(IHostedService)
                            && d.ImplementationType == typeof(TelemetryIngestionService))
                .ToList();
            foreach (var descriptor in ingestion)
            {
                services.Remove(descriptor);
            }
        });
    }

    public async Task SeedAsync(IEnumerable<TelemetryReading> readings)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PlantDbContext>();
        db.Telemetry.AddRange(readings);
        await db.SaveChangesAsync();
    }

    public static TelemetryReading Reading(string machineId, DateTimeOffset timestamp, int parts = 0) => new()
    {
        MachineId = machineId,
        TemperatureC = 40,
        SpindleRpm = 1200,
        PartsProduced = parts,
        Timestamp = timestamp,
        ReceivedAt = timestamp,
    };
}
