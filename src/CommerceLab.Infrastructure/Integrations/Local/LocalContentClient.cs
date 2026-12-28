using CommerceLab.Application.Content;

namespace CommerceLab.Infrastructure.Integrations.Local;

public sealed class LocalContentClient : IContentClient
{
    private static readonly ContentDocument[] Documents =
    [
        new("page", "about", "About this shop",
        [
            "CommerceLab is a sample shop. The products, the brands and the customers are invented.",
            "This page comes from the local content stand-in. Set Prismic:Repository to read it from Prismic instead.",
        ]),
        new("page", "shipping", "Shipping",
        [
            "We pretend to ship to the United States, Canada, France, the United Kingdom and Romania.",
        ]),
    ];

    public Task<ContentDocument?> FindAsync(string type, string uid, CancellationToken cancellationToken) =>
        Task.FromResult(Documents.FirstOrDefault(document => document.Type == type && document.Uid == uid));
}
