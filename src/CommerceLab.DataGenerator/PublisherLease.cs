using System.Text.Json;
using Azure.Data.Tables;
using Azure.Messaging.EventHubs.Producer;
using CommerceLab.Application.Telemetry;
using CommerceLab.Infrastructure.Integrations.Azure;
using Microsoft.Extensions.Configuration;

namespace CommerceLab.DataGenerator;

/// <summary>A publisher together with the connection it owns, if any.</summary>
internal sealed class PublisherLease(ISensorPublisher publisher, IAsyncDisposable? connection = null) : IAsyncDisposable
{
    public ISensorPublisher Publisher { get; } = publisher;

    public static PublisherLease Create(string target, IConfiguration configuration)
    {
        switch (target.ToLowerInvariant())
        {
            case "console":
                return new PublisherLease(new ConsoleSensorPublisher());

            case "table":
                return new PublisherLease(new TableSensorPublisher(
                    new TableClient(Require(configuration, "Storage:ConnectionString"), "SensorReadings")));

            case "eventhub":
                var producer = new EventHubProducerClient(
                    Require(configuration, "EventHubs:ConnectionString"), Require(configuration, "EventHubs:Name"));
                return new PublisherLease(new EventHubSensorPublisher(producer), producer);

            default:
                throw new ArgumentException("--target must be console, table or eventhub.");
        }
    }

    public ValueTask DisposeAsync() => connection?.DisposeAsync() ?? ValueTask.CompletedTask;

    private static string Require(IConfiguration configuration, string key) =>
        configuration[key] is { Length: > 0 } value
            ? value
            : throw new ArgumentException($"The setting {key.Replace(":", "__", StringComparison.Ordinal)} is missing.");
}

internal sealed class ConsoleSensorPublisher : ISensorPublisher
{
    public async Task PublishAsync(IReadOnlyCollection<SensorReading> readings, CancellationToken cancellationToken)
    {
        foreach (SensorReading reading in readings)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await Console.Out.WriteLineAsync(JsonSerializer.Serialize(reading, JsonSerializerOptions.Web));
        }
    }
}

/// <summary>Writes readings to Azure Table Storage, with one partition per device and hour.</summary>
internal sealed class TableSensorPublisher(TableClient table) : ISensorPublisher
{
    private const int MaxTransactionSize = 100;

    public async Task PublishAsync(IReadOnlyCollection<SensorReading> readings, CancellationToken cancellationToken)
    {
        await table.CreateIfNotExistsAsync(cancellationToken);

        // A transaction covers one partition only.
        foreach (var partition in readings.GroupBy(reading => $"{reading.DeviceId}_{reading.RecordedAt.UtcDateTime:yyyyMMddHH}"))
        {
            foreach (SensorReading[] chunk in partition.Chunk(MaxTransactionSize))
            {
                await table.SubmitTransactionAsync(
                    chunk.Select(reading => new TableTransactionAction(
                        TableTransactionActionType.Add,
                        new TableEntity(partition.Key, reading.Id.ToString())
                        {
                            [nameof(reading.DeviceId)] = reading.DeviceId,
                            [nameof(reading.SensorType)] = reading.SensorType,
                            [nameof(reading.Value)] = reading.Value,
                            [nameof(reading.RecordedAt)] = reading.RecordedAt,
                        })),
                    cancellationToken);
            }
        }
    }
}
