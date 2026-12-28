using System.ComponentModel.DataAnnotations;
using CommerceLab.Application.Telemetry;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CommerceLab.Api.Endpoints;

public sealed record SensorReadingRequest(
    [Required, StringLength(100)] string DeviceId,
    [Required, StringLength(50)] string SensorType,
    double Value,
    DateTimeOffset? RecordedAt);

public sealed record PublishReadingsRequest(
    [Required, MinLength(1), MaxLength(500)] IReadOnlyList<SensorReadingRequest> Readings);

public sealed record DeviceSnapshotRequest(
    [Required, StringLength(50)] string Type,
    [Range(0, 1000)] int BatteryLevel,
    DateTimeOffset LastPolledAt);

internal static class TelemetryEndpoints
{
    public static void MapTelemetryEndpoints(this RouteGroupBuilder api)
    {
        RouteGroupBuilder telemetry = api.MapGroup("/telemetry").WithTags("Telemetry");
        telemetry.MapPost("/readings", PublishAsync).WithSummary("Send sensor readings to the event hub");
        telemetry.MapPost("/device-status", MapStatus).WithSummary("Turn a raw device snapshot into a status");
    }

    private static async Task<Accepted> PublishAsync(
        PublishReadingsRequest request, ISensorPublisher publisher, TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();
        await publisher.PublishAsync(
            [.. request.Readings.Select(reading => new SensorReading(
                Guid.NewGuid(), reading.DeviceId, reading.SensorType, reading.Value, reading.RecordedAt ?? now))],
            cancellationToken);
        return TypedResults.Accepted((string?)null);
    }

    private static Ok<DeviceStatus> MapStatus(DeviceSnapshotRequest request, DeviceStatusMapper mapper) =>
        TypedResults.Ok(mapper.Map(new DeviceSnapshot(request.Type, request.BatteryLevel, request.LastPolledAt)));
}
