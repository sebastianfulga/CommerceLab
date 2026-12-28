using System.Net;
using CommerceLab.Application.Content;
using CommerceLab.Infrastructure.Integrations;
using CommerceLab.Infrastructure.Integrations.Prismic;

namespace CommerceLab.UnitTests;

public sealed class PrismicTests
{
    private const string Repository = """{"refs":[{"ref":"draft"},{"ref":"published","isMasterRef":true}]}""";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Reads_rich_text_from_the_published_version()
    {
        var handler = new StubHandler(Repository, """
            {"results":[{"data":{"title":[{"text":"About"}],"body":[{"type":"paragraph","text":"One"},{"type":"image"},{"type":"paragraph","text":"Two"}]}}]}
            """);

        ContentDocument? document = await CreateClient(handler).FindAsync("page", "about", Token);

        Assert.Equal(("About", 2), (document!.Title, document.Paragraphs.Count));
        Assert.Contains("ref=published", handler.Requests[1].Query, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_missing_document_is_null() =>
        Assert.Null(await CreateClient(new StubHandler(Repository, """{"results":[]}""")).FindAsync("page", "about", Token));

    [Theory]
    [InlineData("page", "x\")]][[at(document.type,\"secret")]
    [InlineData("page.uid", "about")]
    [InlineData("page", "")]
    public async Task Text_that_could_change_the_query_is_never_sent(string type, string uid)
    {
        var handler = new StubHandler();

        Assert.Null(await CreateClient(handler).FindAsync(type, uid, Token));
        Assert.Empty(handler.Requests);
    }

    private static PrismicContentClient CreateClient(StubHandler handler) => new(
        new HttpClient(handler) { BaseAddress = new Uri("https://sample.invalid/api/v2/") }, new PrismicOptions { Repository = "sample" });

    private sealed class StubHandler(params string[] responses) : HttpMessageHandler
    {
        private readonly Queue<string> _responses = new(responses);

        public List<Uri> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request.RequestUri!);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(_responses.Dequeue(), System.Text.Encoding.UTF8, "application/json"),
            });
        }
    }
}
