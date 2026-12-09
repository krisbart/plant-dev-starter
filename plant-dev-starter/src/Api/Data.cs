using Microsoft.EntityFrameworkCore;

namespace PlantApi;

public sealed class TelemetryReading
{
    public long Id { get; set; }
    public string MachineId { get; set; } = "";
    public double TemperatureC { get; set; }
    public int SpindleRpm { get; set; }
    public int PartsProduced { get; set; }
    public DateTimeOffset Timestamp { get; set; }
    public DateTimeOffset ReceivedAt { get; set; }
}

public sealed record MachineSummary(string MachineId, int Readings, DateTimeOffset LastSeen);

public sealed class PlantDbContext(DbContextOptions<PlantDbContext> options) : DbContext(options)
{
    public DbSet<TelemetryReading> Telemetry => Set<TelemetryReading>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<TelemetryReading>(e =>
        {
            e.ToTable("TelemetryReadings");
            e.Property(t => t.MachineId).HasMaxLength(64).IsRequired();
            e.HasIndex(t => new { t.MachineId, t.Timestamp });
            e.HasIndex(t => t.Timestamp);
        });
    }
}

public static class DatabaseStartup
{
    // EnsureCreated keeps the practice project simple. In a real codebase, use EF migrations.
    // The retry covers SQL Server still starting up (common in Kubernetes, where there is no depends_on).
    public static async Task EnsureCreatedWithRetryAsync(IServiceProvider services, ILogger logger)
    {
        const int maxAttempts = 10;
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                using var scope = services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<PlantDbContext>();
                await db.Database.EnsureCreatedAsync();
                logger.LogInformation("Database is ready");
                return;
            }
            catch (Exception ex) when (attempt < maxAttempts)
            {
                logger.LogWarning(ex, "Database not ready (attempt {Attempt}/{Max}); retrying in 5s", attempt, maxAttempts);
                await Task.Delay(TimeSpan.FromSeconds(5));
            }
        }
    }
}
