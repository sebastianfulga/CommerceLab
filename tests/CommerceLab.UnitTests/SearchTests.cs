using System.Text.Json;
using CommerceLab.Application;
using CommerceLab.Application.Search;
using CommerceLab.Infrastructure.Integrations.Algolia;
using CommerceLab.Infrastructure.Integrations.Local;
using Mapster;

namespace CommerceLab.UnitTests;

public sealed class SearchTests
{
    private static readonly GeoPoint Manhattan = new(40.7506, -73.9972);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("lip", 2)]
    [InlineData("AUREL lip", 1)]
    [InlineData("nothing", 0)]
    [InlineData(null, 3)]
    public async Task Every_word_has_to_match(string? text, int expected) =>
        Assert.Equal(expected, (await SearchAsync(new ProductSearchQuery { Text = text })).TotalCount);

    [Fact]
    public async Task Filters_can_be_combined()
    {
        ProductSearchResult result = await SearchAsync(new ProductSearchQuery
        {
            Category = "lips",
            Brand = "Aurel",
            MinPrice = 10,
            MaxPrice = 20,
            NewArrivalsOnly = true,
        });

        Assert.Equal("Glass Lip Oil", Assert.Single(result.Items).Name);
        Assert.Equal(1, result.Facets["brand"]["Aurel"]);
    }

    [Theory]
    [InlineData(ProductSort.PriceAscending, new[] { 2, 1, 3 })]
    [InlineData(ProductSort.PriceDescending, new[] { 3, 1, 2 })]
    [InlineData(ProductSort.BestSelling, new[] { 1, 2, 3 })]
    public async Task Sorts(ProductSort sort, int[] expected) =>
        Assert.Equal(expected, (await SearchAsync(new ProductSearchQuery { Sort = sort })).Items.Select(item => item.Id));

    [Fact]
    public async Task Pages_start_at_one()
    {
        ProductSearchResult result = await SearchAsync(new ProductSearchQuery { Page = 2, PageSize = 2 });

        Assert.Equal((3, 2, 2), (result.TotalCount, result.PageCount, result.Page));
        Assert.Equal(3, Assert.Single(result.Items).Id);
    }

    [Fact]
    public async Task Customers_are_found_within_a_radius_nearest_first()
    {
        var search = new LocalCustomerSearch(new FakeCatalogRepository(), ServiceCollectionExtensions.CreateMappingConfiguration());

        var near = await search.SearchAsync(new CustomerSearchQuery { Near = Manhattan, RadiusMiles = 10 }, Token);
        var far = await search.SearchAsync(new CustomerSearchQuery { Near = Manhattan, RadiusMiles = 500 }, Token);

        Assert.Equal(["Avery", "Jordan"], near.Select(customer => customer.FirstName));
        Assert.Equal("Riley", far[^1].FirstName);
    }

    [Fact]
    public void Distance_matches_a_known_value() =>
        Assert.InRange(new GeoPoint(51.5074, -0.1278).DistanceInMilesTo(new GeoPoint(48.8566, 2.3522)), 212, 215);

    [Fact]
    public void Algolia_filters_escape_their_values()
    {
        string filter = new AlgoliaFilter()
            .WhereEquals("city", "x\" OR state:\"NY")
            .WhereEquals("brand", @"back\slash")
            .WhereEquals("color", " ")
            .WhereTrue("isNewArrival", true)
            .WhereBetween("price", 1.5m, null)
            .ToString();

        Assert.Equal("""city:"x\" OR state:\"NY" AND brand:"back\\slash" AND isNewArrival:true AND price >= 1.5""", filter);
    }

    [Fact]
    public void Search_documents_have_the_names_algolia_needs()
    {
        var document = TestData.Customers[0].Adapt<CustomerSearchDocument>(ServiceCollectionExtensions.CreateMappingConfiguration());
        JsonElement json = JsonSerializer.SerializeToElement(document, JsonSerializerOptions.Web);

        Assert.Equal("1", document.ObjectID);
        Assert.Equal(40.7506, json.GetProperty("_geoloc").GetProperty("lat").GetDouble());
    }

    private static Task<ProductSearchResult> SearchAsync(ProductSearchQuery query) =>
        new LocalProductSearch(new FakeCatalogRepository(), ServiceCollectionExtensions.CreateMappingConfiguration())
            .SearchAsync(query, Token);
}
