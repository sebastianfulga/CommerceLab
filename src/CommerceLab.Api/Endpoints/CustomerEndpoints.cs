using System.ComponentModel.DataAnnotations;
using CommerceLab.Application.Search;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CommerceLab.Api.Endpoints;

public sealed record CustomerSearchParameters
{
    [StringLength(100)]
    public string? Text { get; init; }

    [StringLength(100)]
    public string? City { get; init; }

    [StringLength(100)]
    public string? State { get; init; }

    [StringLength(20)]
    public string? PostalCode { get; init; }

    [Range(-90, 90)]
    public double? Latitude { get; init; }

    [Range(-180, 180)]
    public double? Longitude { get; init; }

    [Range(1, 12_000)]
    public double? RadiusMiles { get; init; }
}

internal static class CustomerEndpoints
{
    // Customers are personal data, so this group keeps the default policy: an API key is required.
    public static void MapCustomerEndpoints(this RouteGroupBuilder api) =>
        api.MapGet("/customers", SearchAsync).WithTags("Customers")
            .WithSummary("Search customers by text, by field or by distance from a point");

    private static async Task<Results<Ok<IReadOnlyList<CustomerSearchDocument>>, ProblemHttpResult>> SearchAsync(
        [AsParameters] CustomerSearchParameters parameters, ICustomerSearch search, CancellationToken cancellationToken)
    {
        if (parameters.Latitude.HasValue != parameters.Longitude.HasValue)
        {
            return TypedResults.Problem("Give both latitude and longitude, or neither.", statusCode: StatusCodes.Status400BadRequest);
        }

        return TypedResults.Ok(await search.SearchAsync(
            new CustomerSearchQuery
            {
                Text = parameters.Text,
                City = parameters.City,
                State = parameters.State,
                PostalCode = parameters.PostalCode,
                Near = parameters is { Latitude: { } latitude, Longitude: { } longitude } ? new GeoPoint(latitude, longitude) : null,
                RadiusMiles = parameters.RadiusMiles ?? 25,
            },
            cancellationToken));
    }
}
