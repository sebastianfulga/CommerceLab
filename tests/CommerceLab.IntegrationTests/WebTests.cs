using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace CommerceLab.IntegrationTests;

public sealed partial class WebTests(WebFactory factory) : IClassFixture<WebFactory>
{
    private readonly HttpClient _browser = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("/", "Best sellers")]
    [InlineData("/Catalog", "20 products")]
    [InlineData("/Catalog?text=lip&brand=Aurel", "1 product")]
    [InlineData("/Catalog?pageNumber=2", "20 products")]
    [InlineData("/Cart", "Your cart is empty")]
    [InlineData("/pages/about", "About this shop")]
    [InlineData("/Home/Privacy", "Privacy")]
    public async Task Pages_render(string path, string expected) =>
        Assert.Contains(expected, await _browser.GetStringAsync(new Uri(path, UriKind.Relative), Token), StringComparison.Ordinal);

    [Fact]
    public async Task Pages_carry_security_headers_and_no_inline_code()
    {
        HttpResponseMessage response = await _browser.GetAsync(new Uri("/Catalog", UriKind.Relative), Token);
        string html = await response.Content.ReadAsStringAsync(Token);

        Assert.Contains("default-src 'self'", response.Headers.GetValues("Content-Security-Policy").Single(), StringComparison.Ordinal);
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.DoesNotMatch(@"<script(?![^>]*\bsrc=)|<style|\sstyle=|\son\w+=", html);
    }

    [Fact]
    public async Task Search_text_is_encoded()
    {
        string html = await _browser.GetStringAsync(new Uri("/Catalog?text=%22%3E%3Cscript%3Ealert(1)%3C/script%3E", UriKind.Relative), Token);

        Assert.DoesNotContain("<script>alert", html, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("/pages/missing")]
    [InlineData("/nothing-here")]
    [InlineData("/Checkout/Confirmation/7d8f6c1e-0000-4000-8000-000000000000")]
    public async Task Unknown_pages_are_not_found(string path)
    {
        HttpResponseMessage response = await _browser.GetAsync(new Uri(path, UriKind.Relative), Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("Page not found", await response.Content.ReadAsStringAsync(Token), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/Cart/Add")]
    [InlineData("/Cart/Update")]
    [InlineData("/Checkout")]
    public async Task Forms_from_other_sites_are_refused(string path)
    {
        using var form = new FormUrlEncodedContent(new Dictionary<string, string> { ["productId"] = "1", ["quantity"] = "1" });

        Assert.Equal(HttpStatusCode.BadRequest, (await _browser.PostAsync(new Uri(path, UriKind.Relative), form, Token)).StatusCode);
    }

    [Fact]
    public async Task A_visitor_can_buy_something()
    {
        HttpResponseMessage added = await SubmitAsync("/Catalog", "/Cart/Add", new() { ["productId"] = "7" });
        Assert.Contains(added.Headers.GetValues("Set-Cookie"), cookie =>
            cookie.StartsWith("commercelab.cart=", StringComparison.Ordinal) && cookie.Contains("httponly", StringComparison.OrdinalIgnoreCase));
        Assert.Contains("$22.00", await _browser.GetStringAsync(new Uri("/Cart", UriKind.Relative), Token), StringComparison.Ordinal);

        HttpResponseMessage declined = await SubmitAsync("/Checkout", "/Checkout", CreateCheckout("fake-processor-declined-visa-nonce"));
        Assert.Contains("declined", await declined.Content.ReadAsStringAsync(Token), StringComparison.Ordinal);

        HttpResponseMessage placed = await SubmitAsync("/Checkout", "/Checkout", CreateCheckout("fake-valid-nonce"));
        Assert.Equal(HttpStatusCode.Redirect, placed.StatusCode);

        string confirmation = await _browser.GetStringAsync(placed.Headers.Location, Token);
        Assert.Contains("Order placed", confirmation, StringComparison.Ordinal);
        Assert.Contains("$23.76", confirmation, StringComparison.Ordinal);
        Assert.DoesNotContain("avery@example.com", confirmation, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Main Street", confirmation, StringComparison.Ordinal);
        Assert.Contains("Your cart is empty", await _browser.GetStringAsync(new Uri("/Cart", UriKind.Relative), Token), StringComparison.Ordinal);
    }

    private static Dictionary<string, string> CreateCheckout(string nonce) => new()
    {
        ["Form.Email"] = "avery@example.com",
        ["Form.FirstName"] = "Avery",
        ["Form.LastName"] = "Stone",
        ["Form.Line1"] = "1 Main Street",
        ["Form.City"] = "New York",
        ["Form.State"] = "NY",
        ["Form.PostalCode"] = "10001",
        ["Form.CountryCode"] = "US",
        ["Form.PaymentNonce"] = nonce,
    };

    private async Task<HttpResponseMessage> SubmitAsync(string page, string action, Dictionary<string, string> fields)
    {
        string html = await _browser.GetStringAsync(new Uri(page, UriKind.Relative), Token);
        fields["__RequestVerificationToken"] = AntiforgeryToken().Match(html).Groups[1].Value;
        using var form = new FormUrlEncodedContent(fields);
        return await _browser.PostAsync(new Uri(action, UriKind.Relative), form, Token);
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryToken();
}
