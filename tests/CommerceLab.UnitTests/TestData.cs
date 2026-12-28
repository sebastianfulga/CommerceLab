using CommerceLab.Application;
using CommerceLab.Application.Catalog;
using CommerceLab.Domain;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.DependencyInjection;

namespace CommerceLab.UnitTests;

internal static class TestData
{
    public static Address Address { get; } = new("1 Main Street", null, "New York", "NY", "10001", "US");

    public static Product[] Products { get; } =
    [
        CreateProduct(1, "Satin Lipstick", "Marelle", "Lips", "Vermilion", 22.00m, orderCount: 80),
        CreateProduct(2, "Glass Lip Oil", "Aurel", "Lips", "Clear", 18.50m, orderCount: 40, isNew: true),
        CreateProduct(3, "Bright Serum", "Aurel", "Skincare", "Amber", 54.00m, orderCount: 10),
    ];

    public static Customer[] Customers { get; } =
    [
        CreateCustomer(1, "Avery", "New York", "NY", 40.7506, -73.9972),
        CreateCustomer(2, "Jordan", "Jersey City", "NJ", 40.7195, -74.0431),
        CreateCustomer(3, "Riley", "Boston", "MA", 42.3575, -71.0636),
    ];

    public static HybridCache CreateCache()
    {
        var services = new ServiceCollection();
        services.AddHybridCache();
        return services.BuildServiceProvider().GetRequiredService<HybridCache>();
    }

    private static Product CreateProduct(
        int id, string name, string brand, string category, string color, decimal price, int orderCount, bool isNew = false) => new()
        {
            Id = id,
            Sku = $"SKU-{id}",
            Name = name,
            Description = "",
            Brand = brand,
            Category = category,
            Color = color,
            ColorHex = "#112233",
            Price = price,
            IsNewArrival = isNew,
            OrderCount = orderCount,
        };

    private static Customer CreateCustomer(int id, string name, string city, string state, double latitude, double longitude) => new()
    {
        Id = id,
        FirstName = name,
        LastName = "Test",
        Email = $"{name}@example.com",
        City = city,
        State = state,
        PostalCode = "00000",
        CountryCode = "US",
        Latitude = latitude,
        Longitude = longitude,
    };
}

internal sealed class FakeCatalogRepository : ICatalogRepository
{
    public int ProductReads { get; private set; }

    public List<ProductSale> Sales { get; } = [];

    public Task<IReadOnlyList<Product>> GetProductsAsync(CancellationToken cancellationToken)
    {
        ProductReads++;
        return Task.FromResult<IReadOnlyList<Product>>(TestData.Products);
    }

    public Task<IReadOnlyList<Customer>> GetCustomersAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Customer>>(TestData.Customers);

    public Task RecordSalesAsync(IReadOnlyCollection<ProductSale> sales, CancellationToken cancellationToken)
    {
        Sales.AddRange(sales);
        return Task.CompletedTask;
    }
}
