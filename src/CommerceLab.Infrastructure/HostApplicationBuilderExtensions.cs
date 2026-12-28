using CommerceLab.Application;
using CommerceLab.Application.Carts;
using CommerceLab.Application.Catalog;
using CommerceLab.Application.Checkout;
using CommerceLab.Infrastructure.Integrations;
using CommerceLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace CommerceLab.Infrastructure;

public static class HostApplicationBuilderExtensions
{
    /// <summary>
    /// Registers the application with its database and integrations. Every integration uses its real provider when
    /// it is configured, and a local stand-in only when <c>Integrations:AllowLocalFallbacks</c> is true.
    /// </summary>
    public static IHostApplicationBuilder AddCommerceLab(this IHostApplicationBuilder builder)
    {
        builder.Configuration.AddKeyVaultWhenConfigured();

        builder.Services.AddCommerceApplication();
        builder.Services.AddCommercePersistence(builder.Configuration);
        builder.Services.AddCommerceIntegrations(builder.Configuration);
        builder.Services.AddSingleton<ICartStore, DistributedCartStore>();
        return builder;
    }

    private static void AddCommercePersistence(this IServiceCollection services, IConfiguration configuration)
    {
        string connectionString = SqliteDatabasePath.Resolve(configuration.GetConnectionString("CommerceLab"));

        services.AddDbContext<CommerceDbContext>(options => options.UseSqlite(connectionString));
        services.AddScoped<ICatalogRepository, CatalogRepository>();
        services.AddScoped<IOrderRepository, OrderRepository>();
        services.AddScoped<DatabaseInitializer>();
        services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database", tags: ["ready"]);
    }
}
