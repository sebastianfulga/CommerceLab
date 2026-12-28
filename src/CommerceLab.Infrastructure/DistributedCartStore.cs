using System.Text.Json;
using CommerceLab.Application.Carts;
using CommerceLab.Domain;
using Microsoft.Extensions.Caching.Distributed;

namespace CommerceLab.Infrastructure;

/// <summary>Keeps carts in the distributed cache: Redis when configured, otherwise the memory of this process.</summary>
public sealed class DistributedCartStore(IDistributedCache cache) : ICartStore
{
    private static readonly DistributedCacheEntryOptions Expiry = new() { SlidingExpiration = TimeSpan.FromDays(7) };

    public async Task<Cart?> FindAsync(Guid id, CancellationToken cancellationToken)
    {
        byte[]? stored = await cache.GetAsync(Key(id), cancellationToken);
        return stored is null ? null : new Cart(id, JsonSerializer.Deserialize<CartItem[]>(stored));
    }

    public Task SaveAsync(Cart cart, CancellationToken cancellationToken) =>
        cache.SetAsync(Key(cart.Id), JsonSerializer.SerializeToUtf8Bytes(cart.Items), Expiry, cancellationToken);

    public Task RemoveAsync(Guid id, CancellationToken cancellationToken) => cache.RemoveAsync(Key(id), cancellationToken);

    private static string Key(Guid id) => $"cart:{id:N}";
}
