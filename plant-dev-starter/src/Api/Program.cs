using Microsoft.EntityFrameworkCore;
using PlantApi;

var builder = WebApplication.CreateBuilder(args);

// Structured JSON logs outside Development: easier to ship to a log collector.
if (!builder.Environment.IsDevelopment())
{
    builder.Logging.ClearProviders();
    builder.Logging.AddJsonConsole();
}

var connectionString = builder.Configuration.GetConnectionString("Plant")
    ?? throw new InvalidOperationException(
        "Connection string 'Plant' is missing. Set ConnectionStrings__Plant (see README).");

builder.Services.AddDbContext<PlantDbContext>(o => o.UseSqlServer(connectionString));
builder.Services.Configure<MqttSettings>(builder.Configuration.GetSection(MqttSettings.Section));
builder.Services.AddHostedService<TelemetryIngestionService>();

var app = builder.Build();

await DatabaseStartup.EnsureCreatedWithRetryAsync(app.Services, app.Logger);

// Liveness: the process is up. Readiness: it can also reach SQL Server.
app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.MapGet("/health/ready", async (PlantDbContext db, CancellationToken ct) =>
    await db.Database.CanConnectAsync(ct)
        ? Results.Ok(new { status = "ready" })
        : Results.StatusCode(StatusCodes.Status503ServiceUnavailable));

app.MapGet("/api/telemetry/latest", async (PlantDbContext db, int? take, CancellationToken ct) =>
{
    var count = Math.Clamp(take ?? 50, 1, 500);
    return await db.Telemetry
        .AsNoTracking()
        .OrderByDescending(t => t.Timestamp)
        .Take(count)
        .ToListAsync(ct);
});

app.MapGet("/api/machines", async (PlantDbContext db, CancellationToken ct) =>
    await db.Telemetry
        .AsNoTracking()
        .GroupBy(t => t.MachineId)
        .OrderBy(g => g.Key)
        .Select(g => new MachineSummary(g.Key, g.Count(), g.Max(t => t.Timestamp)))
        .ToListAsync(ct));

app.Run();
