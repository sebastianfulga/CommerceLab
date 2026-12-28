using CommerceLab.Application.Carts;
using CommerceLab.Application.Catalog;
using CommerceLab.Application.Checkout;
using CommerceLab.Application.Telemetry;
using Mapster;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CommerceLab.Application;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddCommerceApplication(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton(CreateMappingConfiguration());
        services.AddHybridCache();

        services.AddScoped<CatalogService>();
        services.AddScoped<CartService>();
        services.AddScoped<AddressVerifier>();
        services.AddScoped<CheckoutService>();
        services.AddSingleton<DeviceStatusMapper>();

        services.AddOptions<CheckoutOptions>()
            .BindConfiguration(CheckoutOptions.SectionName)
            .Validate(options => options.TaxRate is >= 0 and < 1, "Checkout:TaxRate must be at least 0 and below 1.")
            .ValidateOnStart();

        return services;
    }

    /// <summary>Builds a private Mapster configuration instead of using the mutable global one.</summary>
    public static TypeAdapterConfig CreateMappingConfiguration()
    {
        var configuration = new TypeAdapterConfig();
        configuration.Apply(new CatalogMappings());
        configuration.Compile();
        return configuration;
    }
}
