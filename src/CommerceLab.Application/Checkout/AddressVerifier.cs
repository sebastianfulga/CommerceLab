using System.Security.Cryptography;
using System.Text.Json;
using CommerceLab.Domain;
using Microsoft.Extensions.Caching.Hybrid;

namespace CommerceLab.Application.Checkout;

public interface IAddressValidator
{
    Task<AddressValidationResult> ValidateAsync(Address address, CancellationToken cancellationToken);
}

/// <param name="ServiceAvailable">False when the provider could not answer. That result is never cached.</param>
public sealed record AddressValidationResult(bool IsValid, IReadOnlyList<string> Messages, bool ServiceAvailable = true)
{
    public static AddressValidationResult Valid { get; } = new(true, []);

    public static AddressValidationResult Invalid(params IReadOnlyList<string> messages) => new(false, messages);

    public static AddressValidationResult Unavailable { get; } =
        new(false, ["The address could not be checked right now. Try again."], ServiceAvailable: false);
}

/// <summary>
/// Remembers answers per address, so that resubmitting a checkout form does not pay for the same lookup twice.
/// </summary>
public sealed class AddressVerifier(IAddressValidator validator, HybridCache cache)
{
    private static readonly HybridCacheEntryOptions ReadOnly = new()
    {
        Flags = HybridCacheEntryFlags.DisableUnderlyingData,
    };

    public async Task<AddressValidationResult> VerifyAsync(Address address, CancellationToken cancellationToken)
    {
        Address normalized = address.Normalize();
        string key = CreateCacheKey(normalized);

        AddressValidationResult? known = await cache.GetOrCreateAsync<AddressValidationResult?>(
            key, _ => ValueTask.FromResult<AddressValidationResult?>(null), ReadOnly, cancellationToken: cancellationToken);
        if (known is not null)
        {
            return known;
        }

        AddressValidationResult result = await validator.ValidateAsync(normalized, cancellationToken);
        if (result.ServiceAvailable)
        {
            await cache.SetAsync(key, result, cancellationToken: cancellationToken);
        }

        return result;
    }

    /// <summary>Hashes the address, so that personal data does not end up in cache keys.</summary>
    public static string CreateCacheKey(Address address) =>
        "address:" + Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(address)));
}
