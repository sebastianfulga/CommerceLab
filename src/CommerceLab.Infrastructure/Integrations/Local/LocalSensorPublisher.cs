using CommerceLab.Application.Telemetry;
using Microsoft.Extensions.Logging;

namespace CommerceLab.Infrastructure.Integrations.Local;

public sealed class LocalSensorPublisher(ILogger<LocalSensorPublisher> logger) : ISensorPublisher
{
    public Task PublishAsync(IReadOnlyCollection<SensorReading> readings, CancellationToken cancellationToken)
    {
        logger.LogInformation("Received {Count} sensor readings. No event hub is configured, so they are dropped", readings.Count);
        return Task.CompletedTask;
    }
}
