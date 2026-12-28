using System.Net;
using CommerceLab.Api.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace CommerceLab.IntegrationTests;

public sealed class ApiAccessTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("GET", "/api/customers")]
    [InlineData("GET", "/api/admin/integrations")]
    [InlineData("GET", "/api/admin/random-code")]
    [InlineData("POST", "/api/admin/catalog/refresh")]
    [InlineData("POST", "/api/admin/database/migrate")]
    [InlineData("GET", "/api/files")]
    [InlineData("GET", "/api/files/a.txt")]
    [InlineData("POST", "/api/files")]
    [InlineData("PUT", "/api/queues/test-queue")]
    [InlineData("GET", "/api/queues/test-queue/messages")]
    [InlineData("POST", "/api/queues/test-queue/messages")]
    [InlineData("POST", "/api/telemetry/readings")]
    [InlineData("POST", "/api/payments/customers")]
    [InlineData("GET", "/api/payments/customers/1")]
    public async Task Protected_endpoints_refuse_a_missing_or_wrong_key(string method, string path)
    {
        Assert.Equal(HttpStatusCode.Unauthorized, await SendAsync(factory.CreateClient(), method, path));
        Assert.Equal(HttpStatusCode.Unauthorized, await SendAsync(factory.CreateClientWithKey("wrong"), method, path));
        Assert.Equal(HttpStatusCode.Unauthorized, await SendAsync(factory.CreateClientWithKey(ApiFactory.ApiKey + "x"), method, path));
    }

    /// <summary>A new endpoint that turns out public by mistake fails this test.</summary>
    [Fact]
    public void Only_the_listed_endpoints_are_public()
    {
        string[] expected =
        [
            "/", "/api/carts/", "/api/carts/{cartId:guid}", "/api/carts/{cartId:guid}/checkout",
            "/api/carts/{cartId:guid}/items/{productId:int}", "/api/content/{type}/{uid}", "/api/payments/client-token",
            "/api/payments/webhook", "/api/products/", "/api/products/{id:int}", "/health/live", "/health/ready",
        ];

        IEnumerable<string> actual = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            .Select(endpoint => "/" + endpoint.RoutePattern.RawText!.TrimStart('/'))
            .Where(path => !path.StartsWith("/scalar", StringComparison.Ordinal) && !path.StartsWith("/openapi", StringComparison.Ordinal))
            .Distinct()
            .Order(StringComparer.Ordinal);

        Assert.Equal(expected.Order(StringComparer.Ordinal), actual);
    }

    [Theory]
    [InlineData("/health/live")]
    [InlineData("/health/ready")]
    [InlineData("/openapi/v1.json")]
    [InlineData("/api/products")]
    public async Task Public_endpoints_answer_without_a_key(string path) =>
        Assert.Equal(HttpStatusCode.OK, await SendAsync(factory.CreateClient(), "GET", path));

    [Theory]
    [InlineData("Authentication:ApiKey", "too-short", "shorter than 32")]
    [InlineData("Authentication:ApiKey", "development-only-key-never-deploy-this", "development key")]
    [InlineData("Integrations:AllowLocalFallbacks", "false", "Braintree:MerchantId")]
    public async Task Production_refuses_to_start_with_unsafe_settings(string key, string value, string expectedMessage)
    {
        await using var production = new ProductionApiFactory(key, value);

        Exception exception = Assert.ThrowsAny<Exception>(() => production.CreateClient());
        Assert.Contains(expectedMessage, exception.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Production_hides_the_api_description_and_does_not_migrate()
    {
        await using var production = new ProductionApiFactory();
        HttpClient client = production.CreateClient();

        Assert.NotEqual(HttpStatusCode.OK, await SendAsync(client, "GET", "/openapi/v1.json"));
        Assert.NotEqual(HttpStatusCode.OK, await SendAsync(client, "GET", "/scalar"));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, await SendAsync(client, "GET", "/health/ready"));

        client.DefaultRequestHeaders.Add(ApiKeyAuthentication.HeaderName, ApiFactory.ApiKey);
        Assert.Equal(HttpStatusCode.OK, await SendAsync(client, "POST", "/api/admin/database/migrate"));
        Assert.Equal(HttpStatusCode.OK, await SendAsync(client, "GET", "/health/ready"));
    }

    [Fact]
    public async Task Too_many_requests_are_refused()
    {
        await using var limited = new ApiFactory();
        HttpClient client = limited.CreateClient();

        HttpStatusCode last = HttpStatusCode.OK;
        for (int i = 0; i < 301; i++)
        {
            last = await SendAsync(client, "GET", "/health/live");
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, last);
    }

    private static async Task<HttpStatusCode> SendAsync(HttpClient client, string method, string path)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), new Uri(path, UriKind.Relative));
        using HttpResponseMessage response = await client.SendAsync(request, Token);
        return response.StatusCode;
    }
}
