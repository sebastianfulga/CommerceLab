using System.Text.Json.Serialization;
using CommerceLab.Application.Catalog;

namespace CommerceLab.Application.Search;

public interface IProductSearch
{
    Task IndexAsync(IReadOnlyCollection<ProductSearchDocument> products, CancellationToken cancellationToken);

    Task<ProductSearchResult> SearchAsync(ProductSearchQuery query, CancellationToken cancellationToken);

    /// <summary>Raises the order count that the best-selling sort uses.</summary>
    Task RecordSalesAsync(IReadOnlyCollection<ProductSale> sales, CancellationToken cancellationToken);
}

[JsonConverter(typeof(JsonStringEnumConverter<ProductSort>))]
public enum ProductSort
{
    Relevance,
    PriceAscending,
    PriceDescending,
    BestSelling,
}

public sealed record ProductSearchQuery
{
    public const int MaxPageSize = 100;

    public string? Text { get; init; }

    public string? Category { get; init; }

    public string? Brand { get; init; }

    public string? Color { get; init; }

    public decimal? MinPrice { get; init; }

    public decimal? MaxPrice { get; init; }

    public bool NewArrivalsOnly { get; init; }

    public ProductSort Sort { get; init; }

    /// <summary>First page is 1.</summary>
    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 12;
}

public sealed record ProductSearchDocument(
    string ObjectID,
    int Id,
    string Sku,
    string Name,
    string Description,
    string Brand,
    string Category,
    string Color,
    string ColorHex,
    decimal Price,
    bool IsNewArrival,
    int OrderCount);

/// <param name="Facets">Number of matches per value, for each facet (category, brand and color).</param>
public sealed record ProductSearchResult(
    IReadOnlyList<ProductSearchDocument> Items,
    int TotalCount,
    int Page,
    int PageCount,
    IReadOnlyDictionary<string, IReadOnlyDictionary<string, int>> Facets);
