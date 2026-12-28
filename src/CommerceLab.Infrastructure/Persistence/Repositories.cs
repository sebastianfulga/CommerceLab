using CommerceLab.Application.Catalog;
using CommerceLab.Application.Checkout;
using CommerceLab.Domain;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace CommerceLab.Infrastructure.Persistence;

public sealed class CatalogRepository(CommerceDbContext database) : ICatalogRepository
{
    public async Task<IReadOnlyList<Product>> GetProductsAsync(CancellationToken cancellationToken) =>
        await database.Products.AsNoTracking().OrderBy(product => product.Id).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Customer>> GetCustomersAsync(CancellationToken cancellationToken) =>
        await database.Customers.AsNoTracking().OrderBy(customer => customer.Id).ToListAsync(cancellationToken);

    public async Task RecordSalesAsync(IReadOnlyCollection<ProductSale> sales, CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        foreach (ProductSale sale in sales)
        {
            await database.Products
                .Where(product => product.Id == sale.ProductId)
                .ExecuteUpdateAsync(
                    update => update.SetProperty(product => product.OrderCount, product => product.OrderCount + sale.Quantity),
                    cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
    }
}

public sealed class OrderRepository(CommerceDbContext database) : IOrderRepository
{
    private const int SqliteUniqueConstraintViolation = 2067;

    public async Task<bool> TryAddAsync(Order order, CancellationToken cancellationToken)
    {
        database.Orders.Add(order);
        try
        {
            await database.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is SqliteException { SqliteExtendedErrorCode: SqliteUniqueConstraintViolation })
        {
            database.ChangeTracker.Clear();
            return false;
        }
    }

    public Task UpdateAsync(Order order, CancellationToken cancellationToken) =>
        database.SaveChangesAsync(cancellationToken);

    public Task<Order?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        database.Orders.AsNoTracking().Include(order => order.Lines)
            .FirstOrDefaultAsync(order => order.Id == id, cancellationToken);
}
