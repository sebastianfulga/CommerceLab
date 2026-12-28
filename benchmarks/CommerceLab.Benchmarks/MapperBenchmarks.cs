using AutoMapper;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using Mapster;
using Microsoft.Extensions.Logging.Abstractions;

namespace CommerceLab.Benchmarks;

/// <summary>
/// Compares hand-written mapping with Mapster and AutoMapper, for one source, two sources and a list.
/// All three produce the same result, and the setup is not part of the measurement.
/// </summary>
[MemoryDiagnoser]
[GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory)]
[CategoriesColumn]
public class MapperBenchmarks
{
    private readonly ShopperEntity _shopper = new() { Id = 1, FirstName = "Avery", LastName = "Stone", Email = "avery@example.com" };
    private readonly AddressEntity _address = new() { Street = "1 Main Street", City = "New York" };
    private readonly ShopperEntity[] _shoppers =
    [
        .. Enumerable.Range(1, 1000).Select(id => new ShopperEntity
        {
            Id = id, FirstName = "Avery", LastName = "Stone", Email = "avery@example.com",
        }),
    ];

    private readonly TypeAdapterConfig _mapster = CreateMapster();
    private readonly IMapper _autoMapper = CreateAutoMapper();

    [Benchmark(Baseline = true), BenchmarkCategory("One source")]
    public ShopperModel Manual() => Map(_shopper);

    [Benchmark, BenchmarkCategory("One source")]
    public ShopperModel Mapster() => _shopper.Adapt<ShopperModel>(_mapster);

    [Benchmark, BenchmarkCategory("One source")]
    public ShopperModel AutoMapper() => _autoMapper.Map<ShopperModel>(_shopper);

    [Benchmark(Baseline = true), BenchmarkCategory("Two sources")]
    public ShopperModel ManualTwoSources()
    {
        ShopperModel model = Map(_shopper);
        model.Street = _address.Street;
        model.City = _address.City;
        return model;
    }

    [Benchmark, BenchmarkCategory("Two sources")]
    public ShopperModel MapsterTwoSources() => (_shopper, _address).Adapt<ShopperModel>(_mapster);

    [Benchmark, BenchmarkCategory("Two sources")]
    public ShopperModel AutoMapperTwoSources() => _autoMapper.Map<ShopperModel>((_shopper, _address));

    [Benchmark(Baseline = true), BenchmarkCategory("List of 1000")]
    public ShopperModel[] ManualList() => Array.ConvertAll(_shoppers, Map);

    [Benchmark, BenchmarkCategory("List of 1000")]
    public ShopperModel[] MapsterList() => _shoppers.Adapt<ShopperModel[]>(_mapster);

    [Benchmark, BenchmarkCategory("List of 1000")]
    public ShopperModel[] AutoMapperList() => _autoMapper.Map<ShopperModel[]>(_shoppers);

    private static ShopperModel Map(ShopperEntity shopper) => new()
    {
        Id = shopper.Id,
        FullName = shopper.FirstName + " " + shopper.LastName,
        Email = shopper.Email,
    };

    private static TypeAdapterConfig CreateMapster()
    {
        var configuration = new TypeAdapterConfig();
        configuration.NewConfig<ShopperEntity, ShopperModel>()
            .Map(model => model.FullName, shopper => shopper.FirstName + " " + shopper.LastName);
        configuration.NewConfig<(ShopperEntity Shopper, AddressEntity Address), ShopperModel>()
            .Map(model => model.Id, source => source.Shopper.Id)
            .Map(model => model.FullName, source => source.Shopper.FirstName + " " + source.Shopper.LastName)
            .Map(model => model.Email, source => source.Shopper.Email)
            .Map(model => model.Street, source => source.Address.Street)
            .Map(model => model.City, source => source.Address.City);
        configuration.Compile();
        return configuration;
    }

    private static IMapper CreateAutoMapper()
    {
        var configuration = new MapperConfiguration(
            expression =>
            {
                expression.CreateMap<ShopperEntity, ShopperModel>()
                    .ForMember(model => model.FullName, option => option.MapFrom(shopper => shopper.FirstName + " " + shopper.LastName))
                    .ForMember(model => model.Street, option => option.Ignore())
                    .ForMember(model => model.City, option => option.Ignore());
                expression.CreateMap<(ShopperEntity Shopper, AddressEntity Address), ShopperModel>()
                    .ForMember(model => model.Id, option => option.MapFrom(source => source.Shopper.Id))
                    .ForMember(model => model.FullName, option => option.MapFrom(source => source.Shopper.FirstName + " " + source.Shopper.LastName))
                    .ForMember(model => model.Email, option => option.MapFrom(source => source.Shopper.Email))
                    .ForMember(model => model.Street, option => option.MapFrom(source => source.Address.Street))
                    .ForMember(model => model.City, option => option.MapFrom(source => source.Address.City));
            },
            NullLoggerFactory.Instance);
        configuration.AssertConfigurationIsValid();
        return configuration.CreateMapper();
    }
}
