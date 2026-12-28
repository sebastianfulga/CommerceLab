using System.Globalization;

namespace CommerceLab.Application.Telemetry;

public sealed record DeviceSnapshot(string Type, int BatteryLevel, DateTimeOffset LastPolledAt);

public sealed record DeviceStatus(string DisplayName, int BatteryLevel, bool IsOnline, string LastOnline);

/// <summary>Turns a raw device snapshot into what an operator sees.</summary>
public sealed class DeviceStatusMapper(TimeProvider timeProvider)
{
    private const int FullBattery = 100;

    private static readonly TimeSpan MainsPoweredTimeout = TimeSpan.FromHours(6);
    private static readonly TimeSpan BatteryPoweredTimeout = TimeSpan.FromHours(2);

    public DeviceStatus Map(DeviceSnapshot snapshot)
    {
        string displayName = snapshot.Type switch
        {
            "Device" => "Carephone",
            "Button" => "Carephone Button",
            _ => snapshot.Type,
        };

        TimeSpan timeout = snapshot.Type is "Controller" or "Hub" ? MainsPoweredTimeout : BatteryPoweredTimeout;

        return new DeviceStatus(
            displayName,
            Math.Min(snapshot.BatteryLevel, FullBattery),
            snapshot.LastPolledAt > timeProvider.GetUtcNow() - timeout,
            snapshot.LastPolledAt.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
    }
}
