namespace CommerceLab.Domain;

/// <summary>A postal address. <paramref name="CountryCode"/> is an ISO 3166-1 alpha-2 code.</summary>
public sealed record Address(
    string Line1,
    string? Line2,
    string City,
    string? State,
    string PostalCode,
    string CountryCode)
{
    /// <summary>Trims every part and upper-cases the codes, so equal addresses compare equal.</summary>
    public Address Normalize() => new(
        Line1.Trim(),
        string.IsNullOrWhiteSpace(Line2) ? null : Line2.Trim(),
        City.Trim(),
        string.IsNullOrWhiteSpace(State) ? null : State.Trim().ToUpperInvariant(),
        PostalCode.Trim().ToUpperInvariant(),
        CountryCode.Trim().ToUpperInvariant());
}
