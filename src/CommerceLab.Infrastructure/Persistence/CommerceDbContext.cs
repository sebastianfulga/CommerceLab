using CommerceLab.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace CommerceLab.Infrastructure.Persistence;

public sealed class CommerceDbContext(DbContextOptions<CommerceDbContext> options) : DbContext(options)
{
    public DbSet<Product> Products => Set<Product>();

    public DbSet<Customer> Customers => Set<Customer>();

    public DbSet<Order> Orders => Set<Order>();

    // SQLite has no decimal type. Whole cents keep amounts exact and sortable.
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        configurationBuilder.Properties<decimal>().HaveConversion<CentsConverter>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Product>(product =>
        {
            product.Property(p => p.Sku).HasMaxLength(40);
            product.HasIndex(p => p.Sku).IsUnique();
            product.Property(p => p.Name).HasMaxLength(200);
            product.Property(p => p.ColorHex).HasMaxLength(7);
            product.ToTable(table => table.HasCheckConstraint("CK_Products_Price", "\"Price\" >= 0"));
        });

        modelBuilder.Entity<Customer>(customer =>
        {
            customer.Property(c => c.Email).HasMaxLength(254);
            customer.HasIndex(c => c.Email).IsUnique();
        });

        modelBuilder.Entity<Order>(order =>
        {
            order.Property(o => o.Id).ValueGeneratedNever();
            order.ComplexProperty(o => o.ShippingAddress);
            order.HasMany(o => o.Lines).WithOne().HasForeignKey("OrderId").IsRequired().OnDelete(DeleteBehavior.Cascade);
            order.HasIndex(o => o.CartId).IsUnique().HasFilter($"\"Status\" <> {(int)OrderStatus.PaymentFailed}");
        });

        modelBuilder.Entity<OrderLine>().ToTable("OrderLines");
    }

    private sealed class CentsConverter() : ValueConverter<decimal, long>(
        amount => (long)decimal.Round(amount * 100, 0, MidpointRounding.AwayFromZero),
        cents => cents / 100m);
}

/// <summary>Used by <c>dotnet ef</c> only, so that adding a migration needs no running host.</summary>
public sealed class CommerceDbContextFactory : IDesignTimeDbContextFactory<CommerceDbContext>
{
    public CommerceDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<CommerceDbContext>().UseSqlite("Data Source=design-time.db").Options);
}
