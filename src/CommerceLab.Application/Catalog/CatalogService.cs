using CommerceLab.Application.Search;
using CommerceLab.Domain;
using Mapster;
using Microsoft.Extensions.Caching.Hybrid;

namespace CommerceLab.Application.Catalog;

public sealed class CatalogService(
    ICatalogRepository repository,
    IProductSearch productSearch,
    ICustomerSearch customerSearch,
    HybridCache cache,
    TypeAdapterConfig mapping)
{
    private const string ProductsCacheKey = "catalog:products";

    /// <summary>
    /// Reads all products through the cache. HybridCache makes concurrent misses share one database query,
    /// and adds Redis as a second level when it is configured.
    /// </summary>
    public async Task<IReadOnlyList<ProductDto>> GetProductsAsync(CancellationToken cancellationToken) =>
        await cache.GetOrCreateAsync(
            ProductsCacheKey,
            async token => (await repository.GetProductsAsync(token)).Adapt<ProductDto[]>(mapping),
            cancellationToken: cancellationToken);

    public async Task<ProductDto?> FindProductAsync(int id, CancellationToken cancellationToken) =>
        (await GetProductsAsync(cancellationToken)).FirstOrDefault(product => product.Id == id);

    /// <summary>Drops the cached products and pushes products and customers to the search provider.</summary>
    public async Task<CatalogRefreshResult> RefreshAsync(CancellationToken cancellationToken)
    {
        await cache.RemoveAsync(ProductsCacheKey, cancellationToken);

        IReadOnlyList<Product> products = await repository.GetProductsAsync(cancellationToken);
        await productSearch.IndexAsync(products.Adapt<ProductSearchDocument[]>(mapping), cancellationToken);

        IReadOnlyList<Customer> customers = await repository.GetCustomersAsync(cancellationToken);
        await customerSearch.IndexAsync(customers.Adapt<CustomerSearchDocument[]>(mapping), cancellationToken);

        return new CatalogRefreshResult(products.Count, customers.Count);
    }
}

public sealed record CatalogRefreshResult(int Products, int Customers);
