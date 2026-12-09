// Publishes fake machine telemetry to MQTT, the way shop-floor equipment (or a Kepware/edge
// gateway in front of PLCs) would. Topic: plant/{machineId}/telemetry. Payload: JSON.
using System.Text.Json;
using MQTTnet;
using MQTTnet.Client;

var host = Environment.GetEnvironmentVariable("MQTT_HOST") ?? "localhost";
var port = int.TryParse(Environment.GetEnvironmentVariable("MQTT_PORT"), out var p) ? p : 1883;
var machines = (Environment.GetEnvironmentVariable("MACHINES") ?? "press-01,welder-02,blanker-03")
    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
var interval = TimeSpan.FromSeconds(
    double.TryParse(Environment.GetEnvironmentVariable("INTERVAL_SECONDS"), out var s) ? s : 2);

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); };
AppDomain.CurrentDomain.ProcessExit += (_, _) => cts.Cancel(); // docker stop sends SIGTERM

var factory = new MqttFactory();
using var client = factory.CreateMqttClient();
var options = new MqttClientOptionsBuilder()
    .WithTcpServer(host, port)
    .WithClientId($"simulator-{Environment.MachineName}")
    .Build();

var json = new JsonSerializerOptions(JsonSerializerDefaults.Web);
var rng = new Random();

Console.WriteLine($"Simulator: {machines.Length} machines -> mqtt://{host}:{port} every {interval.TotalSeconds}s");

while (!cts.IsCancellationRequested)
{
    try
    {
        if (!client.IsConnected)
        {
            await client.ConnectAsync(options, cts.Token);
            Console.WriteLine("Connected to MQTT broker");
        }

        foreach (var machine in machines)
        {
            var reading = new
            {
                machineId = machine,
                temperatureC = Math.Round(60 + rng.NextDouble() * 25, 1),
                spindleRpm = rng.Next(800, 3200),
                partsProduced = rng.Next(0, 4),
                timestamp = DateTimeOffset.UtcNow,
            };

            var message = new MqttApplicationMessageBuilder()
                .WithTopic($"plant/{machine}/telemetry")
                .WithPayload(JsonSerializer.Serialize(reading, json))
                .Build();

            await client.PublishAsync(message, cts.Token);
        }
    }
    catch (OperationCanceledException)
    {
        break;
    }
    catch (Exception ex)
    {
        Console.WriteLine($"MQTT error: {ex.Message}. Retrying...");
    }

    try
    {
        await Task.Delay(interval, cts.Token);
    }
    catch (OperationCanceledException)
    {
        break;
    }
}

Console.WriteLine("Simulator stopped");
