using CommerceLab.Domain;

namespace CommerceLab.Application.Catalog;

public interface ICatalogRepository
{
    Task<IReadOnlyList<Product>> GetProductsAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<Customer>> GetCustomersAsync(CancellationToken cancellationToken);

    /// <summary>Adds the sold units to each product in one atomic statement per product.</summary>
    Task RecordSalesAsync(IReadOnlyCollection<ProductSale> sales, CancellationToken cancellationToken);
}

public sealed record ProductSale(int ProductId, int Quantity);
