using System.Globalization;
using CommerceLab.Application.Telemetry;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;

namespace CommerceLab.Functions;

public sealed record TurbineRepairRequest(int? Capacity, int? Hours);

public sealed record TurbineRepairResponse(string Message, string RevenueOpportunity, string CostToFix);

public static class TurbineRepairFunction
{
    [Function("TurbineRepair")]
    public static async Task<IActionResult> RunAsync(
        [HttpTrigger(AuthorizationLevel.Function, "post")] HttpRequest request)
    {
        if (await JsonBody.TryReadAsync<TurbineRepairRequest>(request) is not { Capacity: >= 0 and var capacity, Hours: >= 0 and var hours })
        {
            return new BadRequestObjectResult("Please pass capacity and hours in the request body");
        }

        TurbineRepairEstimate estimate = TurbineRepairCalculator.Estimate(capacity, hours);
        return new OkObjectResult(new TurbineRepairResponse(
            estimate.RepairPaysOff ? "Yes" : "No", Format(estimate.RevenueOpportunity), Format(estimate.CostToFix)));
    }

    private static string Format(decimal amount) => "$" + amount.ToString("0.##", CultureInfo.InvariantCulture);
}
