using System.ComponentModel.DataAnnotations;
using CommerceLab.Application.Carts;
using CommerceLab.Application.Checkout;
using CommerceLab.Application.Integrations;
using CommerceLab.Application.Search;
using CommerceLab.Domain;

namespace CommerceLab.Web.Models;

public sealed record HomeViewModel(IReadOnlyList<ProductSearchDocument> BestSellers, IReadOnlyList<IntegrationStatus> Integrations);

public sealed record ErrorViewModel(int? Status, string RequestId);

public sealed class CatalogFilter
{
    [StringLength(100)]
    public string? Text { get; set; }

    [StringLength(100)]
    public string? Category { get; set; }

    [StringLength(100)]
    public string? Brand { get; set; }

    public bool New { get; set; }

    [EnumDataType(typeof(ProductSort))]
    public ProductSort Sort { get; set; }

    // Not "Page": MVC reserves that route value.
    [Range(1, 1000)]
    public int PageNumber { get; set; } = 1;
}

public sealed record CatalogViewModel(CatalogFilter Filter, ProductSearchResult Result);

public sealed record CheckoutViewModel(CheckoutForm Form, CartDto Cart);

public sealed class CheckoutForm
{
    [Required, EmailAddress, StringLength(254)]
    public string Email { get; set; } = "";

    [Required, StringLength(100), Display(Name = "First name")]
    public string FirstName { get; set; } = "";

    [Required, StringLength(100), Display(Name = "Last name")]
    public string LastName { get; set; } = "";

    [Required, StringLength(200), Display(Name = "Street and house number")]
    public string Line1 { get; set; } = "";

    [StringLength(200), Display(Name = "Apartment or floor (optional)")]
    public string? Line2 { get; set; }

    [Required, StringLength(100)]
    public string City { get; set; } = "";

    [StringLength(50), Display(Name = "State or province")]
    public string? State { get; set; }

    [Required, StringLength(20), Display(Name = "Postal code")]
    public string PostalCode { get; set; } = "";

    [Required, StringLength(2, MinimumLength = 2), Display(Name = "Country")]
    public string CountryCode { get; set; } = "US";

    [Required, StringLength(200), Display(Name = "Test payment")]
    public string PaymentNonce { get; set; } = "";

    public CheckoutRequest ToRequest() => new(
        Email, FirstName, LastName, new Address(Line1, Line2, City, State, PostalCode, CountryCode), PaymentNonce);
}
