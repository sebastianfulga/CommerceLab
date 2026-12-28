using System.Text;
using CommerceLab.Functions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace CommerceLab.UnitTests;

public sealed class FunctionTests
{
    [Theory]
    [InlineData("""{"capacity":1000,"hours":4}""", "Yes", "$2880", "$1100")]
    [InlineData("""{"capacity":"101","hours":"1"}""", "No", "$290.88", "$350")]
    public async Task Turbine_repair_keeps_its_response(string body, string message, string revenue, string cost)
    {
        IActionResult result = await TurbineRepairFunction.RunAsync(CreateRequest(body));

        Assert.Equal(new TurbineRepairResponse(message, revenue, cost), Assert.IsType<OkObjectResult>(result).Value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("""{"capacity":5}""")]
    [InlineData("""{"capacity":-1,"hours":2}""")]
    public async Task Turbine_repair_refuses_incomplete_input(string body) =>
        Assert.IsType<BadRequestObjectResult>(await TurbineRepairFunction.RunAsync(CreateRequest(body)));

    [Theory]
    [InlineData("?name=Avery", "", "Hello, Avery.")]
    [InlineData("", """{"name":"Jordan"}""", "Hello, Jordan.")]
    [InlineData("", "", "Pass a name in the query string or in the request body for a personal greeting.")]
    public async Task Greets(string query, string body, string expected) =>
        Assert.Equal(expected, Assert.IsType<OkObjectResult>(await GreetingFunctions.GreetAsync(CreateRequest(body, query))).Value);

    private static HttpRequest CreateRequest(string body, string query = "")
    {
        var context = new DefaultHttpContext();
        context.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(body));
        context.Request.QueryString = new QueryString(query);
        return context.Request;
    }
}
