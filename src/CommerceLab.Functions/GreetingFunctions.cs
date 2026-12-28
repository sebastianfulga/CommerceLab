using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;

namespace CommerceLab.Functions;

public sealed record GreetingRequest(string? Name);

public static class GreetingFunctions
{
    [Function("Welcome")]
    public static IActionResult Welcome(
        [HttpTrigger(AuthorizationLevel.Function, "get", "post")] HttpRequest request) =>
        new OkObjectResult("Welcome to Azure Functions!");

    [Function("Greeting")]
    public static async Task<IActionResult> GreetAsync(
        [HttpTrigger(AuthorizationLevel.Function, "get", "post")] HttpRequest request)
    {
        string? name = request.Query["name"];
        name ??= (await JsonBody.TryReadAsync<GreetingRequest>(request))?.Name;

        return new OkObjectResult(string.IsNullOrEmpty(name)
            ? "Pass a name in the query string or in the request body for a personal greeting."
            : $"Hello, {name}.");
    }
}
