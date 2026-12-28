using CommerceLab.Application.Telemetry;
using Microsoft.Extensions.Time.Testing;

namespace CommerceLab.UnitTests;

public sealed class TelemetryTests
{
    private static readonly DateTimeOffset Now = new(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly DeviceStatusMapper _mapper = new(new FakeTimeProvider(Now));

    [Theory]
    [InlineData("Device", "Carephone")]
    [InlineData("Button", "Carephone Button")]
    [InlineData("Hub", "Hub")]
    public void Names_devices(string type, string expected) =>
        Assert.Equal(expected, _mapper.Map(new DeviceSnapshot(type, 50, Now)).DisplayName);

    [Theory]
    [InlineData("Hub", 5, true)]
    [InlineData("Hub", 7, false)]
    [InlineData("Button", 1, true)]
    [InlineData("Button", 3, false)]
    public void Mains_powered_devices_may_be_silent_for_longer(string type, int hoursSilent, bool isOnline) =>
        Assert.Equal(isOnline, _mapper.Map(new DeviceSnapshot(type, 50, Now.AddHours(-hoursSilent))).IsOnline);

    [Fact]
    public void Battery_is_capped_and_time_is_utc()
    {
        DeviceStatus status = _mapper.Map(new DeviceSnapshot("Hub", 120, Now.ToOffset(TimeSpan.FromHours(3))));

        Assert.Equal((100, "2026-06-01 12:00:00"), (status.BatteryLevel, status.LastOnline));
    }

    [Theory]
    [InlineData(1000, 4, true, 2880, 1100)]
    [InlineData(100, 4, false, 288, 1100)]
    public void Repair_pays_off_when_revenue_exceeds_cost(int capacity, int hours, bool paysOff, int revenue, int cost) =>
        Assert.Equal(new TurbineRepairEstimate(paysOff, revenue, cost), TurbineRepairCalculator.Estimate(capacity, hours));
}
