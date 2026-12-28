using System.Text.Json;
using Azure.Messaging.EventHubs;
using Azure.Messaging.EventHubs.Producer;
using CommerceLab.Application.Messaging;
using CommerceLab.Application.Telemetry;

namespace CommerceLab.Infrastructure.Integrations.Azure;

public sealed class EventHubSensorPublisher(EventHubProducerClient producer) : ISensorPublisher
{
    public async Task PublishAsync(IReadOnlyCollection<SensorReading> readings, CancellationToken cancellationToken)
    {
        // The partition key keeps the readings of one device in order.
        foreach (IGrouping<string, SensorReading> device in readings.GroupBy(reading => reading.DeviceId))
        {
            var pending = new Queue<EventData>(device.Select(reading =>
                new EventData(JsonSerializer.SerializeToUtf8Bytes(reading, JsonSerializerOptions.Web))));
            var options = new CreateBatchOptions { PartitionKey = device.Key };

            while (pending.Count > 0)
            {
                using EventDataBatch batch = await producer.CreateBatchAsync(options, cancellationToken);
                while (pending.TryPeek(out EventData? data) && batch.TryAdd(data))
                {
                    pending.Dequeue();
                }

                if (batch.Count == 0)
                {
                    throw new MessageTooLargeException("A reading is too large for Azure Event Hubs.");
                }

                await producer.SendAsync(batch, cancellationToken);
            }
        }
    }
}
