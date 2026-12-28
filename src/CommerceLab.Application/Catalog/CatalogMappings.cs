using CommerceLab.Application.Search;
using CommerceLab.Domain;
using Mapster;

namespace CommerceLab.Application.Catalog;

public sealed class CatalogMappings : IRegister
{
    public void Register(TypeAdapterConfig config)
    {
        config.NewConfig<Product, ProductDto>();

        config.NewConfig<Product, ProductSearchDocument>()
            .Map(destination => destination.ObjectID, source => source.Id.ToString(System.Globalization.CultureInfo.InvariantCulture));

        config.NewConfig<Customer, CustomerSearchDocument>()
            .Map(destination => destination.ObjectID, source => source.Id.ToString(System.Globalization.CultureInfo.InvariantCulture))
            .Map(destination => destination.GeoLocation, source => new GeoPoint(source.Latitude, source.Longitude));
    }
}
