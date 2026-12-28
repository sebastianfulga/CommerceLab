using CommerceLab.Application;
using CommerceLab.Application.Carts;
using CommerceLab.Application.Catalog;
using CommerceLab.Domain;
using CommerceLab.Infrastructure;
using CommerceLab.Infrastructure.Integrations.Local;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace CommerceLab.UnitTests;

public sealed class CartTests
{
    private readonly FakeCatalogRepository _repository = new();
    private readonly CartService _carts;

    public CartTests()
    {
        var mapping = ServiceCollectionExtensions.CreateMappingConfiguration();
        var catalog = new CatalogService(
            _repository, new LocalProductSearch(_repository, mapping), new LocalCustomerSearch(_repository, mapping),
            TestData.CreateCache(), mapping);
        var store = new DistributedCartStore(new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions())));
        _carts = new CartService(store, catalog);
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Prices_come_from_the_catalog()
    {
        CartDto cart = await _carts.CreateAsync(Token);

        await _carts.AddAsync(cart.Id, 1, 2, Token);
        CartUpdateResult result = await _carts.AddAsync(cart.Id, 2, 1, Token);

        Assert.Equal(CartUpdateOutcome.Updated, result.Outcome);
        Assert.Equal(62.50m, result.Cart!.Subtotal);
        Assert.Equal([44.00m, 18.50m], result.Cart.Lines.Select(line => line.LineTotal));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(Cart.MaxQuantityPerItem + 1)]
    [InlineData(int.MaxValue)]
    public async Task Adding_an_invalid_quantity_changes_nothing(int quantity)
    {
        CartDto cart = await _carts.CreateAsync(Token);

        Assert.Equal(CartUpdateOutcome.InvalidQuantity, (await _carts.AddAsync(cart.Id, 1, quantity, Token)).Outcome);
        Assert.Empty((await _carts.FindAsync(cart.Id, Token))!.Lines);
    }

    [Fact]
    public async Task Adding_stops_at_the_maximum()
    {
        CartDto cart = await _carts.CreateAsync(Token);
        await _carts.AddAsync(cart.Id, 1, 60, Token);

        CartUpdateResult result = await _carts.AddAsync(cart.Id, 1, 60, Token);

        Assert.Equal(Cart.MaxQuantityPerItem, Assert.Single(result.Cart!.Lines).Quantity);
    }

    [Fact]
    public async Task Quantity_zero_removes_the_product()
    {
        CartDto cart = await _carts.CreateAsync(Token);
        await _carts.AddAsync(cart.Id, 1, 1, Token);

        Assert.Empty((await _carts.SetQuantityAsync(cart.Id, 1, 0, Token)).Cart!.Lines);
    }

    [Fact]
    public async Task Unknown_products_and_carts_are_refused()
    {
        CartDto cart = await _carts.CreateAsync(Token);

        Assert.Equal(CartUpdateOutcome.ProductNotFound, (await _carts.AddAsync(cart.Id, 999, 1, Token)).Outcome);
        Assert.Equal(CartUpdateOutcome.CartNotFound, (await _carts.AddAsync(Guid.NewGuid(), 1, 1, Token)).Outcome);
        Assert.Null(await _carts.FindAsync(Guid.NewGuid(), Token));
    }

    [Fact]
    public async Task Products_are_read_once_and_then_cached()
    {
        CartDto cart = await _carts.CreateAsync(Token);
        await _carts.AddAsync(cart.Id, 1, 1, Token);
        await _carts.AddAsync(cart.Id, 2, 1, Token);

        Assert.Equal(1, _repository.ProductReads);
    }
}
