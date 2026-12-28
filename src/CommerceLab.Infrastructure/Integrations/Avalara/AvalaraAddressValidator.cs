using Avalara.AvaTax.RestClient;
using CommerceLab.Application.Checkout;
using CommerceLab.Domain;
using Microsoft.Extensions.Logging;

namespace CommerceLab.Infrastructure.Integrations.Avalara;

public sealed class AvalaraAddressValidator(IAvaTaxClient client, ILogger<AvalaraAddressValidator> logger) : IAddressValidator
{
    public static IAvaTaxClient CreateClient(AvalaraOptions options)
    {
        if (!Enum.TryParse(options.Environment, ignoreCase: true, out AvaTaxEnvironment environment)
            || !Enum.IsDefined(environment))
        {
            throw new InvalidOperationException("Avalara:Environment must be Sandbox or Production.");
        }

        var http = new HttpClient(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(5) })
        {
            Timeout = TimeSpan.FromSeconds(15),
        };
        return new AvaTaxClient(
                http, "CommerceLab", IntegrationRegistration.ClientVersion, Environment.MachineName, environment, null)
            .WithSecurity(options.AccountId, options.LicenseKey);
    }

    public async Task<AddressValidationResult> ValidateAsync(Address address, CancellationToken cancellationToken)
    {
        AddressResolutionModel? response;
        try
        {
            response = await client.ResolveAddressPostAsync(new AddressValidationInfo
            {
                line1 = address.Line1,
                line2 = address.Line2,
                city = address.City,
                region = address.State,
                postalCode = address.PostalCode,
                country = address.CountryCode,
            }).WaitAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            // Details go to the log only: they can hold the address and the account.
            logger.LogError(exception, "Avalara could not check an address");
            return AddressValidationResult.Unavailable;
        }

        if (response is null)
        {
            logger.LogError("Avalara returned no response");
            return AddressValidationResult.Unavailable;
        }

        string[] errors =
        [
            .. (response.messages ?? [])
                .Where(message => string.Equals(message.severity, "error", StringComparison.OrdinalIgnoreCase))
                .Select(message => message.summary ?? message.details ?? "The address is not valid."),
        ];

        if (errors.Length > 0)
        {
            return AddressValidationResult.Invalid(errors);
        }

        return response.validatedAddresses is { Count: > 0 }
            ? AddressValidationResult.Valid
            : AddressValidationResult.Invalid("The address was not found.");
    }
}
