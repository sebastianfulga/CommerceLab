using CommerceLab.Domain;
using CommerceLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CommerceLab.IntegrationTests;

public sealed class PersistenceTests : IAsyncDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"commercelab-test-{Guid.NewGuid():N}.db");

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public ValueTask DisposeAsync()
    {
        File.Delete(_path);
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task Migrating_and_seeding_again_keeps_the_data()
    {
        await InitializeAsync();
        await using (CommerceDbContext database = Open())
        {
            await database.Products.Where(product => product.Id == 1)
                .ExecuteUpdateAsync(update => update.SetProperty(product => product.Price, 99.95m), Token);
        }

        Assert.Empty(await InitializeAsync());

        await using CommerceDbContext reopened = Open();
        Assert.Equal(20, await reopened.Products.CountAsync(Token));
        Assert.Equal(99.95m, (await reopened.Products.SingleAsync(product => product.Id == 1, Token)).Price);
    }

    [Fact]
    public async Task The_model_has_no_change_without_a_migration()
    {
        await using CommerceDbContext database = Open();

        Assert.False(database.Database.HasPendingModelChanges());
    }

    [Fact]
    public async Task A_cart_has_one_order_unless_the_payment_failed()
    {
        await InitializeAsync();
        var cartId = Guid.NewGuid();
        Order first = CreateOrder(cartId);

        await using CommerceDbContext database = Open();
        var orders = new OrderRepository(database);
        Assert.True(await orders.TryAddAsync(first, Token));

        await using (CommerceDbContext other = Open())
        {
            Assert.False(await new OrderRepository(other).TryAddAsync(CreateOrder(cartId), Token));
        }

        first.MarkPaymentFailed();
        await orders.UpdateAsync(first, Token);
        Assert.True(await orders.TryAddAsync(CreateOrder(cartId), Token));
    }

    [Fact]
    public async Task An_order_is_read_back_unchanged()
    {
        await InitializeAsync();
        Order order = CreateOrder(Guid.NewGuid());
        await using (CommerceDbContext database = Open())
        {
            await new OrderRepository(database).TryAddAsync(order, Token);
        }

        await using CommerceDbContext reopened = Open();
        Order? found = await new OrderRepository(reopened).FindAsync(order.Id, Token);

        Assert.Equal((21.99m, order.ShippingAddress, order.CreatedAt), (found!.Total, found.ShippingAddress, found.CreatedAt));
        Assert.Equal(20.36m, Assert.Single(found.Lines).UnitPrice);
    }

    private static Order CreateOrder(Guid cartId) => new()
    {
        Id = Guid.NewGuid(),
        CartId = cartId,
        Email = "avery@example.com",
        FirstName = "Avery",
        LastName = "Stone",
        ShippingAddress = new Address("1 Main Street", null, "New York", "NY", "10001", "US"),
        Lines = [new OrderLine { ProductId = 1, ProductName = "Tint", UnitPrice = 20.36m, Quantity = 1 }],
        Subtotal = 20.36m,
        Tax = 1.63m,
        Total = 21.99m,
        CreatedAt = new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero),
    };

    private CommerceDbContext Open() =>
        new(new DbContextOptionsBuilder<CommerceDbContext>().UseSqlite($"Data Source={_path};Pooling=False").Options);

    private async Task<IReadOnlyList<string>> InitializeAsync()
    {
        await using CommerceDbContext database = Open();
        var initializer = new DatabaseInitializer(database);
        IReadOnlyList<string> applied = await initializer.MigrateAsync(Token);
        await initializer.SeedAsync(Token);
        return applied;
    }
}
