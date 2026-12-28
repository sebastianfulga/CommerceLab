using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;

namespace CommerceLab.Infrastructure.Persistence;

public sealed class DatabaseInitializer(CommerceDbContext database)
{
    /// <summary>Applies pending migrations.</summary>
    /// <returns>The migrations that were applied.</returns>
    public async Task<IReadOnlyList<string>> MigrateAsync(CancellationToken cancellationToken)
    {
        string[] pending = [.. await database.Database.GetPendingMigrationsAsync(cancellationToken)];
        await database.Database.MigrateAsync(cancellationToken);
        return pending;
    }

    /// <summary>Adds the sample catalog and customers to an empty database. Existing rows are never touched.</summary>
    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        if (!await database.Products.AnyAsync(cancellationToken))
        {
            database.Products.AddRange(SampleData.CreateProducts());
        }

        if (!await database.Customers.AnyAsync(cancellationToken))
        {
            database.Customers.AddRange(SampleData.CreateCustomers());
        }

        await database.SaveChangesAsync(cancellationToken);
    }
}

public static class DatabaseInitializerExtensions
{
    /// <summary>Migrates and seeds in Development only. Elsewhere, migrating is a deliberate step.</summary>
    public static async Task InitializeDevelopmentDatabaseAsync(this IHost host)
    {
        if (!host.Services.GetRequiredService<IHostEnvironment>().IsDevelopment())
        {
            return;
        }

        await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
        var initializer = scope.ServiceProvider.GetRequiredService<DatabaseInitializer>();
        await initializer.MigrateAsync(CancellationToken.None);
        await initializer.SeedAsync(CancellationToken.None);
    }
}

public sealed class DatabaseHealthCheck(CommerceDbContext database) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default) =>
        !await database.Database.CanConnectAsync(cancellationToken)
            ? HealthCheckResult.Unhealthy("The database cannot be opened.")
            : (await database.Database.GetPendingMigrationsAsync(cancellationToken)).Any()
                ? HealthCheckResult.Unhealthy("The database has pending migrations.")
                : HealthCheckResult.Healthy();
}
