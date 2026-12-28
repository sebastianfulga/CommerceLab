using CommerceLab.Application.Catalog;
using CommerceLab.Application.Search;
using CommerceLab.Domain;
using Mapster;

namespace CommerceLab.Infrastructure.Integrations.Local;

/// <summary>Searches the database rows in memory. Good enough for the sample catalog, not for a large one.</summary>
public sealed class LocalProductSearch(ICatalogRepository repository, TypeAdapterConfig mapping) : IProductSearch
{
    // The database is the index, so there is nothing to push.
    public Task IndexAsync(IReadOnlyCollection<ProductSearchDocument> products, CancellationToken cancellationToken) =>
        Task.CompletedTask;

    public Task RecordSalesAsync(IReadOnlyCollection<ProductSale> sales, CancellationToken cancellationToken) =>
        Task.CompletedTask;

    public async Task<ProductSearchResult> SearchAsync(ProductSearchQuery query, CancellationToken cancellationToken)
    {
        IEnumerable<Product> matches = (await repository.GetProductsAsync(cancellationToken))
            .Where(product => TextMatcher.Matches(
                query.Text, product.Name, product.Brand, product.Category, product.Color, product.Description, product.Sku))
            .Where(product => TextMatcher.EqualsOrEmpty(query.Category, product.Category))
            .Where(product => TextMatcher.EqualsOrEmpty(query.Brand, product.Brand))
            .Where(product => TextMatcher.EqualsOrEmpty(query.Color, product.Color))
            .Where(product => !query.NewArrivalsOnly || product.IsNewArrival)
            .Where(product => product.Price >= (query.MinPrice ?? 0) && product.Price <= (query.MaxPrice ?? decimal.MaxValue));

        Product[] sorted =
        [
            .. query.Sort switch
            {
                ProductSort.PriceAscending => matches.OrderBy(product => product.Price),
                ProductSort.PriceDescending => matches.OrderByDescending(product => product.Price),
                ProductSort.BestSelling => matches.OrderByDescending(product => product.OrderCount),
                _ => matches,
            },
        ];

        return new ProductSearchResult(
            sorted.Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).Adapt<ProductSearchDocument[]>(mapping),
            sorted.Length,
            query.Page,
            (int)Math.Ceiling(sorted.Length / (double)query.PageSize),
            new Dictionary<string, IReadOnlyDictionary<string, int>>
            {
                ["category"] = Count(sorted, product => product.Category),
                ["brand"] = Count(sorted, product => product.Brand),
                ["color"] = Count(sorted, product => product.Color),
            });
    }

    private static Dictionary<string, int> Count(Product[] products, Func<Product, string> facet) =>
        products.CountBy(facet).OrderBy(pair => pair.Key, StringComparer.Ordinal).ToDictionary();
}

public sealed class LocalCustomerSearch(ICatalogRepository repository, TypeAdapterConfig mapping) : ICustomerSearch
{
    public Task IndexAsync(IReadOnlyCollection<CustomerSearchDocument> customers, CancellationToken cancellationToken) =>
        Task.CompletedTask;

    public async Task<IReadOnlyList<CustomerSearchDocument>> SearchAsync(
        CustomerSearchQuery query, CancellationToken cancellationToken)
    {
        IEnumerable<CustomerSearchDocument> matches = (await repository.GetCustomersAsync(cancellationToken))
            .Adapt<CustomerSearchDocument[]>(mapping)
            .Where(customer => TextMatcher.Matches(
                query.Text, customer.FirstName, customer.LastName, customer.Email, customer.City, customer.State, customer.PostalCode))
            .Where(customer => TextMatcher.EqualsOrEmpty(query.City, customer.City))
            .Where(customer => TextMatcher.EqualsOrEmpty(query.State, customer.State))
            .Where(customer => TextMatcher.EqualsOrEmpty(query.PostalCode, customer.PostalCode));

        if (query.Near is { } near)
        {
            matches = matches
                .Where(customer => near.DistanceInMilesTo(customer.GeoLocation) <= query.RadiusMiles)
                .OrderBy(customer => near.DistanceInMilesTo(customer.GeoLocation));
        }

        return [.. matches];
    }
}

internal static class TextMatcher
{
    /// <summary>Every word has to appear in one of the fields.</summary>
    public static bool Matches(string? text, params ReadOnlySpan<string> fields)
    {
        foreach (string word in (text ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            bool found = false;
            foreach (string field in fields)
            {
                found |= field.Contains(word, StringComparison.OrdinalIgnoreCase);
            }

            if (!found)
            {
                return false;
            }
        }

        return true;
    }

    public static bool EqualsOrEmpty(string? wanted, string actual) =>
        string.IsNullOrWhiteSpace(wanted) || string.Equals(wanted.Trim(), actual, StringComparison.OrdinalIgnoreCase);
}
