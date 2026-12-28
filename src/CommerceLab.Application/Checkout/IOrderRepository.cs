using CommerceLab.Domain;

namespace CommerceLab.Application.Checkout;

public interface IOrderRepository
{
    /// <summary>Returns false when the cart already has an order whose payment did not fail.</summary>
    Task<bool> TryAddAsync(Order order, CancellationToken cancellationToken);

    Task UpdateAsync(Order order, CancellationToken cancellationToken);

    Task<Order?> FindAsync(Guid id, CancellationToken cancellationToken);
}
