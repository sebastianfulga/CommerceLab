using System.Globalization;
using Algolia.Search.Clients;
using Algolia.Search.Models.Search;
using CommerceLab.Application.Catalog;
using CommerceLab.Application.Search;
using AlgoliaAction = Algolia.Search.Models.Search.Action;

namespace CommerceLab.Infrastructure.Integrations.Algolia;

/// <summary>
/// One primary index sorted by relevance, and one replica per other sort order. Algolia sorts at indexing time,
/// so choosing an order means choosing an index.
/// </summary>
public sealed class AlgoliaProductSearch(ISearchClient client, AlgoliaOptions options) : IProductSearch
{
    private static readonly List<string> Facets = ["category", "brand", "color"];

    private static readonly Dictionary<ProductSort, (string Suffix, string Ranking)> Replicas = new()
    {
        [ProductSort.PriceAscending] = ("_price_asc", "asc(price)"),
        [ProductSort.PriceDescending] = ("_price_desc", "desc(price)"),
        [ProductSort.BestSelling] = ("_bestselling", "desc(orderCount)"),
    };

    private string PrimaryIndex => $"{options.IndexPrefix}_products";

    public async Task IndexAsync(IReadOnlyCollection<ProductSearchDocument> products, CancellationToken cancellationToken)
    {
        IndexSettings primary = CreateSettings();
        primary.Replicas = [.. Replicas.Values.Select(replica => PrimaryIndex + replica.Suffix)];
        await client.SetSettingsAsync(PrimaryIndex, primary, cancellationToken: cancellationToken);

        foreach ((string suffix, string ranking) in Replicas.Values)
        {
            IndexSettings replica = CreateSettings();
            replica.Ranking = [ranking, "typo", "geo", "words", "filters", "proximity", "attribute", "exact", "custom"];
            await client.SetSettingsAsync(PrimaryIndex + suffix, replica, cancellationToken: cancellationToken);
        }

        await client.SaveObjectsAsync(PrimaryIndex, products, cancellationToken: cancellationToken);
    }

    public async Task<ProductSearchResult> SearchAsync(ProductSearchQuery query, CancellationToken cancellationToken)
    {
        string index = Replicas.TryGetValue(query.Sort, out var replica) ? PrimaryIndex + replica.Suffix : PrimaryIndex;

        SearchResponse<ProductSearchDocument> response = await client.SearchSingleIndexAsync<ProductSearchDocument>(
            index,
            new SearchParams(new SearchParamsObject
            {
                Query = query.Text ?? "",
                Filters = new AlgoliaFilter()
                    .WhereEquals("category", query.Category)
                    .WhereEquals("brand", query.Brand)
                    .WhereEquals("color", query.Color)
                    .WhereTrue("isNewArrival", query.NewArrivalsOnly)
                    .WhereBetween("price", query.MinPrice, query.MaxPrice)
                    .ToString(),
                Facets = Facets,
                Page = query.Page - 1,
                HitsPerPage = query.PageSize,
            }),
            cancellationToken: cancellationToken);

        return new ProductSearchResult(
            response.Hits,
            response.NbHits ?? response.Hits.Count,
            query.Page,
            response.NbPages ?? 1,
            (response.Facets ?? []).ToDictionary(
                facet => facet.Key, IReadOnlyDictionary<string, int> (facet) => facet.Value));
    }

    public Task RecordSalesAsync(IReadOnlyCollection<ProductSale> sales, CancellationToken cancellationToken)
    {
        // "Increment" is applied by Algolia, so two orders at the same moment do not overwrite each other.
        List<BatchRequest> requests =
        [
            .. sales.Select(sale => new BatchRequest(
                AlgoliaAction.PartialUpdateObjectNoCreate,
                new Dictionary<string, object>
                {
                    ["objectID"] = sale.ProductId.ToString(CultureInfo.InvariantCulture),
                    ["orderCount"] = new Dictionary<string, object> { ["_operation"] = "Increment", ["value"] = sale.Quantity },
                })),
        ];

        return client.BatchAsync(PrimaryIndex, new BatchWriteParams(requests), cancellationToken: cancellationToken);
    }

    private static IndexSettings CreateSettings() => new()
    {
        SearchableAttributes = ["name", "brand", "category", "color", "description", "sku"],
        AttributesForFaceting = [.. Facets, "filterOnly(isNewArrival)"],
    };
}
