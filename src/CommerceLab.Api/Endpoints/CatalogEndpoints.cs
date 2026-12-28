using System.ComponentModel.DataAnnotations;
using CommerceLab.Application.Catalog;
using CommerceLab.Application.Content;
using CommerceLab.Application.Search;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CommerceLab.Api.Endpoints;

public sealed record ProductSearchParameters
{
    [StringLength(100)]
    public string? Text { get; init; }

    [StringLength(100)]
    public string? Category { get; init; }

    [StringLength(100)]
    public string? Brand { get; init; }

    [StringLength(100)]
    public string? Color { get; init; }

    [Range(0, 1_000_000)]
    public decimal? MinPrice { get; init; }

    [Range(0, 1_000_000)]
    public decimal? MaxPrice { get; init; }

    public bool? NewArrivalsOnly { get; init; }

    public ProductSort? Sort { get; init; }

    [Range(1, 1000)]
    public int? Page { get; init; }

    [Range(1, ProductSearchQuery.MaxPageSize)]
    public int? PageSize { get; init; }
}

internal static class CatalogEndpoints
{
    public static void MapCatalogEndpoints(this RouteGroupBuilder api)
    {
        RouteGroupBuilder products = api.MapGroup("/products").WithTags("Catalog").AllowAnonymous();
        products.MapGet("/", SearchAsync).WithSummary("Search, filter and sort products");
        products.MapGet("/{id:int}", FindAsync).WithSummary("Get one product");

        api.MapGet("/content/{type}/{uid}", FindContentAsync)
            .WithTags("Content").WithSummary("Get a page from the content system").AllowAnonymous();
    }

    private static async Task<Ok<ProductSearchResult>> SearchAsync(
        [AsParameters] ProductSearchParameters parameters, IProductSearch search, CancellationToken cancellationToken) =>
        TypedResults.Ok(await search.SearchAsync(
            new ProductSearchQuery
            {
                Text = parameters.Text,
                Category = parameters.Category,
                Brand = parameters.Brand,
                Color = parameters.Color,
                MinPrice = parameters.MinPrice,
                MaxPrice = parameters.MaxPrice,
                NewArrivalsOnly = parameters.NewArrivalsOnly ?? false,
                Sort = parameters.Sort ?? ProductSort.Relevance,
                Page = parameters.Page ?? 1,
                PageSize = parameters.PageSize ?? 12,
            },
            cancellationToken));

    private static async Task<Results<Ok<ProductDto>, NotFound>> FindAsync(
        int id, CatalogService catalog, CancellationToken cancellationToken) =>
        await catalog.FindProductAsync(id, cancellationToken) is { } product
            ? TypedResults.Ok(product)
            : TypedResults.NotFound();

    private static async Task<Results<Ok<ContentDocument>, NotFound>> FindContentAsync(
        string type, string uid, IContentClient content, CancellationToken cancellationToken) =>
        ContentIdentifier.IsValid(type) && ContentIdentifier.IsValid(uid)
        && await content.FindAsync(type, uid, cancellationToken) is { } document
            ? TypedResults.Ok(document)
            : TypedResults.NotFound();
}
