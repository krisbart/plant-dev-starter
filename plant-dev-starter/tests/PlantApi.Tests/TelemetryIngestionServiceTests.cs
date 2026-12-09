using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace PlantApi.Tests;

public sealed class TelemetryIngestionServiceTests : IDisposable
{
    private const string Topic = "plant/cnc-01/telemetry";

    private readonly ServiceProvider _services;
    private readonly ListLogger<TelemetryIngestionService> _logger = new();
    private readonly TelemetryIngestionService _service;

    public TelemetryIngestionServiceTests()
    {
        var databaseName = $"ingestion-tests-{Guid.NewGuid()}";
        _services = new ServiceCollection()
            .AddDbContext<PlantDbContext>(o => o.UseInMemoryDatabase(databaseName))
            .BuildServiceProvider();
        _service = new TelemetryIngestionService(
            _services.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(new MqttSettings()),
            _logger);
    }

    public void Dispose() => _services.Dispose();

    private async Task<List<TelemetryReading>> StoredReadingsAsync()
    {
        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PlantDbContext>();
        return await db.Telemetry.AsNoTracking().ToListAsync(TestContext.Current.CancellationToken);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("{\"machineId\": \"cnc-01\",")]
    [InlineData("[1, 2, 3]")]
    [InlineData("{\"machineId\": \"cnc-01\", \"spindleRpm\": \"fast\"}")]
    public async Task Ignores_malformed_json_without_throwing(string payload)
    {
        await _service.HandleMessageAsync(Topic, payload, TestContext.Current.CancellationToken);

        Assert.Empty(await StoredReadingsAsync());
        Assert.Contains(_logger.Entries, e => e.Level == LogLevel.Warning);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("{\"machineId\": \"   \", \"temperatureC\": 40}")]
    public async Task Ignores_payloads_without_a_machine_id(string payload)
    {
        await _service.HandleMessageAsync(Topic, payload, TestContext.Current.CancellationToken);

        Assert.Empty(await StoredReadingsAsync());
        var entry = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Equal($"Ignored empty or invalid message on {Topic}", entry.Message);
    }

    [Fact]
    public async Task Stores_a_valid_payload()
    {
        const string payload = """
            {"machineId":"cnc-01","temperatureC":41.5,"spindleRpm":1200,"partsProduced":7,
             "timestamp":"2026-01-01T08:00:00+00:00"}
            """;

        await _service.HandleMessageAsync(Topic, payload, TestContext.Current.CancellationToken);

        var reading = Assert.Single(await StoredReadingsAsync());
        Assert.Equal("cnc-01", reading.MachineId);
        Assert.Equal(41.5, reading.TemperatureC);
        Assert.Equal(1200, reading.SpindleRpm);
        Assert.Equal(7, reading.PartsProduced);
        Assert.Equal(new DateTimeOffset(2026, 1, 1, 8, 0, 0, TimeSpan.Zero), reading.Timestamp);
        Assert.Empty(_logger.Entries);
    }

    private sealed class ListLogger<T> : ILogger<T>
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            Entries.Add((logLevel, formatter(state, exception)));
    }
}
