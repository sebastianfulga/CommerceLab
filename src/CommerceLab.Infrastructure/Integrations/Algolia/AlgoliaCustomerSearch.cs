using System.Globalization;
using Algolia.Search.Clients;
using Algolia.Search.Models.Search;
using CommerceLab.Application.Search;

namespace CommerceLab.Infrastructure.Integrations.Algolia;

public sealed class AlgoliaCustomerSearch(ISearchClient client, AlgoliaOptions options) : ICustomerSearch
{
    private string Index => $"{options.IndexPrefix}_customers";

    public async Task IndexAsync(IReadOnlyCollection<CustomerSearchDocument> customers, CancellationToken cancellationToken)
    {
        await client.SetSettingsAsync(
            Index,
            new IndexSettings
            {
                SearchableAttributes = ["firstName", "lastName", "email", "city", "state", "postalCode", "countryCode"],
                AttributesForFaceting = ["filterOnly(city)", "filterOnly(state)", "filterOnly(postalCode)"],
            },
            cancellationToken: cancellationToken);
        await client.SaveObjectsAsync(Index, customers, cancellationToken: cancellationToken);
    }

    public async Task<IReadOnlyList<CustomerSearchDocument>> SearchAsync(
        CustomerSearchQuery query, CancellationToken cancellationToken)
    {
        var parameters = new SearchParamsObject
        {
            Query = query.Text ?? "",
            Filters = new AlgoliaFilter()
                .WhereEquals("city", query.City)
                .WhereEquals("state", query.State)
                .WhereEquals("postalCode", query.PostalCode)
                .ToString(),
        };

        if (query.Near is { } near)
        {
            parameters.AroundLatLng = string.Create(CultureInfo.InvariantCulture, $"{near.Latitude}, {near.Longitude}");
            parameters.AroundRadius = new AroundRadius((int)Math.Max(1, query.RadiusMiles * GeoPoint.MetersPerMile));
        }

        return (await client.SearchSingleIndexAsync<CustomerSearchDocument>(
            Index, new SearchParams(parameters), cancellationToken: cancellationToken)).Hits;
    }
}
