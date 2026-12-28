using System.Text.RegularExpressions;
using CommerceLab.Application.Checkout;
using CommerceLab.Domain;

namespace CommerceLab.Infrastructure.Integrations.Local;

/// <summary>Checks the shape of an address. It cannot tell whether the address exists.</summary>
public sealed partial class LocalAddressValidator : IAddressValidator
{
    public Task<AddressValidationResult> ValidateAsync(Address address, CancellationToken cancellationToken)
    {
        var messages = new List<string>();

        if (!address.Line1.Any(char.IsAsciiDigit))
        {
            messages.Add("The street needs a house number.");
        }

        Regex? postalCode = address.CountryCode switch
        {
            "US" => UnitedStates(),
            "CA" => Canada(),
            "GB" => UnitedKingdom(),
            "FR" => France(),
            "RO" => Romania(),
            _ => null,
        };

        if (postalCode is null)
        {
            messages.Add("We do not ship to this country.");
        }
        else if (!postalCode.IsMatch(address.PostalCode))
        {
            messages.Add("The postal code does not fit the country.");
        }

        if (address.CountryCode is "US" or "CA" && address.State is not { Length: 2 })
        {
            messages.Add("Use the two-letter code for the state or province.");
        }

        return Task.FromResult(messages.Count == 0 ? AddressValidationResult.Valid : AddressValidationResult.Invalid(messages));
    }

    [GeneratedRegex(@"\A[0-9]{5}(-[0-9]{4})?\z")]
    private static partial Regex UnitedStates();

    [GeneratedRegex(@"\A[A-Z][0-9][A-Z] ?[0-9][A-Z][0-9]\z")]
    private static partial Regex Canada();

    [GeneratedRegex(@"\A[A-Z]{1,2}[0-9][A-Z0-9]? ?[0-9][A-Z]{2}\z")]
    private static partial Regex UnitedKingdom();

    [GeneratedRegex(@"\A[0-9]{5}\z")]
    private static partial Regex France();

    [GeneratedRegex(@"\A[0-9]{6}\z")]
    private static partial Regex Romania();
}
