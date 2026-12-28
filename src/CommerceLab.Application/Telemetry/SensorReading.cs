namespace CommerceLab.Application.Telemetry;

public sealed record SensorReading(Guid Id, string DeviceId, string SensorType, double Value, DateTimeOffset RecordedAt);

public interface ISensorPublisher
{
    /// <summary>Sends the readings in as few batches as the transport allows.</summary>
    Task PublishAsync(IReadOnlyCollection<SensorReading> readings, CancellationToken cancellationToken);
}
