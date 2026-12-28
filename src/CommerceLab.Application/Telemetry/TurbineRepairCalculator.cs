namespace CommerceLab.Application.Telemetry;

public sealed record TurbineRepairEstimate(bool RepairPaysOff, decimal RevenueOpportunity, decimal CostToFix);

/// <summary>Compares a day of lost revenue with the cost of repairing a turbine.</summary>
public static class TurbineRepairCalculator
{
    private const decimal RevenuePerKilowattHour = 0.12m;
    private const decimal TechnicianCostPerHour = 250m;
    private const decimal FixedTurbineCost = 100m;

    public static TurbineRepairEstimate Estimate(int capacityKilowatts, int repairHours)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(capacityKilowatts);
        ArgumentOutOfRangeException.ThrowIfNegative(repairHours);

        decimal revenue = capacityKilowatts * RevenuePerKilowattHour * 24;
        decimal cost = (repairHours * TechnicianCostPerHour) + FixedTurbineCost;
        return new TurbineRepairEstimate(revenue > cost, revenue, cost);
    }
}
