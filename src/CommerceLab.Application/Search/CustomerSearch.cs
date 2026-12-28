using System.Text.Json.Serialization;

namespace CommerceLab.Application.Search;

public interface ICustomerSearch
{
    Task IndexAsync(IReadOnlyCollection<CustomerSearchDocument> customers, CancellationToken cancellationToken);

    Task<IReadOnlyList<CustomerSearchDocument>> SearchAsync(CustomerSearchQuery query, CancellationToken cancellationToken);
}

/// <summary>Text and field filters, optionally limited to a radius around a point.</summary>
public sealed record CustomerSearchQuery
{
    public string? Text { get; init; }

    public string? City { get; init; }

    public string? State { get; init; }

    public string? PostalCode { get; init; }

    public GeoPoint? Near { get; init; }

    public double RadiusMiles { get; init; } = 25;
}

public sealed record GeoPoint(
    [property: JsonPropertyName("lat")] double Latitude,
    [property: JsonPropertyName("lng")] double Longitude)
{
    public const double MetersPerMile = 1609.344;

    private const double EarthRadiusMiles = 3958.8;

    /// <summary>Great-circle distance (haversine).</summary>
    public double DistanceInMilesTo(GeoPoint other)
    {
        double latitudeDelta = double.DegreesToRadians(other.Latitude - Latitude);
        double longitudeDelta = double.DegreesToRadians(other.Longitude - Longitude);
        double a = Math.Pow(Math.Sin(latitudeDelta / 2), 2)
            + (Math.Cos(double.DegreesToRadians(Latitude)) * Math.Cos(double.DegreesToRadians(other.Latitude))
                * Math.Pow(Math.Sin(longitudeDelta / 2), 2));
        return 2 * EarthRadiusMiles * Math.Asin(Math.Min(1, Math.Sqrt(a)));
    }
}

public sealed record CustomerSearchDocument(
    string ObjectID,
    int Id,
    string FirstName,
    string LastName,
    string Email,
    string City,
    string State,
    string PostalCode,
    string CountryCode,
    [property: JsonPropertyName("_geoloc")] GeoPoint GeoLocation);
