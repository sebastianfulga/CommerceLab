using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace CommerceLab.IntegrationTests;

public sealed class ApiFlowTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _anonymous = factory.CreateClient();
    private readonly HttpClient _client = factory.CreateClientWithKey();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Search_filters_sorts_and_counts()
    {
        JsonElement result = await GetAsync(_anonymous, "/api/products?category=Lips&sort=PriceAscending&pageSize=2");

        Assert.Equal(4, result.GetProperty("totalCount").GetInt32());
        Assert.Equal(14.00m, result.GetProperty("items")[0].GetProperty("price").GetDecimal());
        Assert.Equal(2, result.GetProperty("items").GetArrayLength());
        Assert.Equal(2, result.GetProperty("facets").GetProperty("brand").GetProperty("Marelle").GetInt32());
    }

    [Theory]
    [InlineData("/api/products?pageSize=0")]
    [InlineData("/api/products?pageSize=101")]
    [InlineData("/api/products?page=0")]
    [InlineData("/api/products?sort=nonsense")]
    [InlineData("/api/products?minPrice=-1")]
    public async Task Search_refuses_invalid_input(string path) =>
        Assert.Equal(HttpStatusCode.BadRequest, (await _anonymous.GetAsync(new Uri(path, UriKind.Relative), Token)).StatusCode);

    [Fact]
    public async Task A_cart_can_be_paid_once()
    {
        string cart = await CreateCartAsync(productId: 7, quantity: 2);

        // Two submits at the same moment, as after a double click.
        HttpResponseMessage[] responses = await Task.WhenAll(CheckoutAsync(cart), CheckoutAsync(cart));

        HttpResponseMessage placed = Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Conflict);
        JsonElement order = await placed.Content.ReadFromJsonAsync<JsonElement>(Token);
        Assert.Equal("Paid", order.GetProperty("status").GetString());
        Assert.Equal(47.52m, order.GetProperty("total").GetDecimal());
        Assert.Equal(HttpStatusCode.NotFound, (await _anonymous.GetAsync(new Uri(cart, UriKind.Relative), Token)).StatusCode);

        JsonElement messages = await GetAsync(_client, "/api/queues/orders/messages?max=32");
        Assert.Contains(order.GetProperty("orderId").GetString()!, messages.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Refused_checkouts_say_why()
    {
        string cart = await CreateCartAsync(productId: 1, quantity: 1);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await CheckoutAsync(cart, postalCode: "123")).StatusCode);
        Assert.Equal(HttpStatusCode.PaymentRequired, (await CheckoutAsync(cart, nonce: "declined")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await CheckoutAsync(cart, email: "not-an-email")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await CheckoutAsync(cart)).StatusCode);
    }

    [Fact]
    public async Task Cart_quantities_are_checked()
    {
        string cart = await CreateCartAsync(productId: 1, quantity: 1);

        foreach (int quantity in new[] { -1, 100 })
        {
            HttpResponseMessage response = await _anonymous.PutAsJsonAsync($"{cart}/items/1", new { quantity }, Token);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        Assert.Equal(
            HttpStatusCode.NotFound,
            (await _anonymous.PutAsJsonAsync($"{cart}/items/9999", new { quantity = 1 }, Token)).StatusCode);
    }

    [Fact]
    public async Task Files_round_trip_and_are_never_overwritten()
    {
        Assert.Equal(HttpStatusCode.Created, (await UploadAsync("report.txt", "hello")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await UploadAsync("report.txt", "replaced")).StatusCode);

        HttpResponseMessage download = await _client.GetAsync(new Uri("/api/files/report.txt", UriKind.Relative), Token);
        Assert.Equal("hello", await download.Content.ReadAsStringAsync(Token));
        Assert.Equal("attachment", download.Content.Headers.ContentDisposition!.DispositionType);
    }

    [Theory]
    [InlineData("../../appsettings.json")]
    [InlineData(@"C:\Windows\win.ini")]
    [InlineData("/etc/passwd")]
    [InlineData(".hidden")]
    [InlineData("a b.txt")]
    public async Task Uploads_refuse_names_that_look_like_paths(string name) =>
        Assert.Equal(HttpStatusCode.BadRequest, (await UploadAsync(name, "x")).StatusCode);

    [Theory]
    [InlineData("..%2F..%2Fappsettings.json")]
    [InlineData("%2e%2e%5cappsettings.json")]
    public async Task Downloads_never_leave_the_storage(string name) =>
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync(new Uri("/api/files/" + name, UriKind.Relative), Token)).StatusCode);

    [Fact]
    public async Task Queues_can_be_created_filled_and_read()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync(new Uri("/api/queues/demo-queue", UriKind.Relative), Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync(new Uri("/api/queues/demo-queue/messages", UriKind.Relative), Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.PutAsync(new Uri("/api/queues/demo-queue", UriKind.Relative), null, Token)).StatusCode);

        await _client.PostAsJsonAsync("/api/queues/demo-queue/messages", new { messages = new[] { "now" } }, Token);
        await _client.PostAsJsonAsync("/api/queues/demo-queue/messages", new { messages = new[] { "later" }, delaySeconds = 600 }, Token);

        Assert.Equal("""["now"]""", (await GetAsync(_client, "/api/queues/demo-queue/messages")).ToString());
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PutAsync(new Uri("/api/queues/Bad_Name", UriKind.Relative), null, Token)).StatusCode);
    }

    [Fact]
    public async Task Customers_are_found_by_distance()
    {
        JsonElement customers = await GetAsync(_client, "/api/customers?latitude=40.75&longitude=-74&radiusMiles=10");

        Assert.Equal(["Avery", "Jordan"], customers.EnumerateArray().Select(customer => customer.GetProperty("firstName").GetString()));
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await _client.GetAsync(new Uri("/api/customers?latitude=40.75", UriKind.Relative), Token)).StatusCode);
    }

    [Fact]
    public async Task An_unsigned_webhook_is_refused()
    {
        using var form = new FormUrlEncodedContent(new Dictionary<string, string> { ["bt_signature"] = "x", ["bt_payload"] = "y" });

        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await _anonymous.PostAsync(new Uri("/api/payments/webhook", UriKind.Relative), form, Token)).StatusCode);
    }

    [Fact]
    public async Task Administration_reports_no_secrets()
    {
        JsonElement integrations = await GetAsync(_client, "/api/admin/integrations");

        Assert.Equal(8, integrations.GetArrayLength());
        Assert.All(integrations.EnumerateArray(), integration => Assert.Equal(
            ["capability", "isLive", "provider"], integration.EnumerateObject().Select(property => property.Name).Order()));

        HttpResponseMessage refresh = await _client.PostAsync(new Uri("/api/admin/catalog/refresh", UriKind.Relative), null, Token);
        Assert.Equal(20, (await refresh.Content.ReadFromJsonAsync<JsonElement>(Token)).GetProperty("products").GetInt32());
    }

    [Fact]
    public async Task Telemetry_maps_and_accepts_readings()
    {
        HttpResponseMessage status = await _client.PostAsJsonAsync(
            "/api/telemetry/device-status", new { type = "Button", batteryLevel = 120, lastPolledAt = DateTimeOffset.UtcNow }, Token);
        JsonElement body = await status.Content.ReadFromJsonAsync<JsonElement>(Token);
        Assert.Equal((100, true), (body.GetProperty("batteryLevel").GetInt32(), body.GetProperty("isOnline").GetBoolean()));

        Assert.Equal(HttpStatusCode.Accepted, (await _client.PostAsJsonAsync(
            "/api/telemetry/readings", new { readings = new[] { new { deviceId = "d1", sensorType = "Door", value = 1 } } }, Token)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostAsJsonAsync(
            "/api/telemetry/readings", new { readings = new[] { new { deviceId = "", sensorType = "Door", value = 1 } } }, Token)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostAsJsonAsync(
            "/api/telemetry/readings", new { readings = Array.Empty<object>() }, Token)).StatusCode);
    }

    private static async Task<JsonElement> GetAsync(HttpClient client, string path) =>
        await client.GetFromJsonAsync<JsonElement>(path, Token);

    private async Task<string> CreateCartAsync(int productId, int quantity)
    {
        HttpResponseMessage created = await _anonymous.PostAsync(new Uri("/api/carts", UriKind.Relative), null, Token);
        string cart = created.Headers.Location!.ToString();
        (await _anonymous.PutAsJsonAsync($"{cart}/items/{productId}", new { quantity }, Token)).EnsureSuccessStatusCode();
        return cart;
    }

    private Task<HttpResponseMessage> CheckoutAsync(
        string cart, string postalCode = "10001", string nonce = "fake-valid-nonce", string email = "avery@example.com") =>
        _anonymous.PostAsJsonAsync($"{cart}/checkout", new
        {
            email,
            firstName = "Avery",
            lastName = "Stone",
            shippingAddress = new { line1 = "1 Main Street", city = "New York", state = "NY", postalCode, countryCode = "US" },
            paymentNonce = nonce,
        }, Token);

    private async Task<HttpResponseMessage> UploadAsync(string name, string content)
    {
        using var form = new MultipartFormDataContent { { new StringContent(content), "file", name } };
        return await _client.PostAsync(new Uri("/api/files", UriKind.Relative), form, Token);
    }
}
