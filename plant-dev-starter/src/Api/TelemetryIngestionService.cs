using System.Text.Json;
using Microsoft.Extensions.Options;
using MQTTnet;
using MQTTnet.Client;

namespace PlantApi;

public sealed class MqttSettings
{
    public const string Section = "Mqtt";
    public string Host { get; set; } = "localhost";
    public int Port { get; set; } = 1883;
    public string TopicFilter { get; set; } = "plant/+/telemetry";
}

public sealed record TelemetryMessage(
    string MachineId,
    double TemperatureC,
    int SpindleRpm,
    int PartsProduced,
    DateTimeOffset Timestamp);

/// <summary>
/// Subscribes to machine telemetry on the MQTT broker and stores each message in SQL Server.
/// Reconnects automatically if the broker restarts.
/// </summary>
public sealed class TelemetryIngestionService(
    IServiceScopeFactory scopeFactory,
    IOptions<MqttSettings> options,
    ILogger<TelemetryIngestionService> logger) : BackgroundService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;
        var factory = new MqttFactory();
        using var client = factory.CreateMqttClient();

        client.ApplicationMessageReceivedAsync += e =>
            HandleMessageAsync(e.ApplicationMessage.Topic, e.ApplicationMessage.ConvertPayloadToString(), stoppingToken);

        var clientOptions = new MqttClientOptionsBuilder()
            .WithTcpServer(settings.Host, settings.Port)
            .WithClientId($"plant-api-{Environment.MachineName}")
            .Build();

        var subscribeOptions = new MqttClientSubscribeOptionsBuilder()
            .WithTopicFilter(settings.TopicFilter)
            .Build();

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                if (!client.IsConnected)
                {
                    try
                    {
                        await client.ConnectAsync(clientOptions, stoppingToken);
                        await client.SubscribeAsync(subscribeOptions, stoppingToken);
                        logger.LogInformation("Connected to MQTT {Host}:{Port}, subscribed to {Filter}",
                            settings.Host, settings.Port, settings.TopicFilter);
                    }
                    catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                    {
                        logger.LogWarning("MQTT broker {Host}:{Port} not reachable ({Message}); retrying",
                            settings.Host, settings.Port, ex.Message);
                    }
                }

                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
        catch (OperationCanceledException)
        {
            // Normal shutdown.
        }
    }

    /// <summary>
    /// Parses one telemetry payload and stores it. Invalid or empty payloads are logged and ignored.
    /// </summary>
    public async Task HandleMessageAsync(string topic, string payload, CancellationToken stoppingToken)
    {
        try
        {
            var message = JsonSerializer.Deserialize<TelemetryMessage>(payload, JsonOptions);
            if (message is null || string.IsNullOrWhiteSpace(message.MachineId))
            {
                logger.LogWarning("Ignored empty or invalid message on {Topic}", topic);
                return;
            }

            using var scope = scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<PlantDbContext>();
            db.Telemetry.Add(new TelemetryReading
            {
                MachineId = message.MachineId,
                TemperatureC = message.TemperatureC,
                SpindleRpm = message.SpindleRpm,
                PartsProduced = message.PartsProduced,
                Timestamp = message.Timestamp,
                ReceivedAt = DateTimeOffset.UtcNow,
            });
            await db.SaveChangesAsync(stoppingToken);
        }
        catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Failed to store message from {Topic}", topic);
        }
    }
}
