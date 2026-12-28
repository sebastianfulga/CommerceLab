using CommerceLab.Application.Carts;
using CommerceLab.Domain;
using Microsoft.AspNetCore.Mvc;

namespace CommerceLab.Web.Controllers;

public sealed class CartController(CartCookie cookie, CartService carts) : Controller
{
    public async Task<IActionResult> Index(CancellationToken cancellationToken) =>
        View(await cookie.FindCartAsync(cancellationToken));

    [HttpPost]
    public async Task<IActionResult> Add(int productId, CancellationToken cancellationToken)
    {
        Guid cartId = await cookie.GetOrCreateCartIdAsync(cancellationToken);
        return Respond(await carts.AddAsync(cartId, productId, quantity: 1, cancellationToken));
    }

    [HttpPost]
    public async Task<IActionResult> Update(int productId, int quantity, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid || cookie.Id is not { } cartId)
        {
            return RedirectToAction(nameof(Index));
        }

        return Respond(await carts.SetQuantityAsync(cartId, productId, quantity, cancellationToken));
    }

    private IActionResult Respond(CartUpdateResult result)
    {
        if (result.Outcome == CartUpdateOutcome.ProductNotFound)
        {
            return NotFound();
        }

        if (result.Outcome == CartUpdateOutcome.InvalidQuantity)
        {
            TempData["Message"] = $"Choose a quantity from 0 to {Cart.MaxQuantityPerItem}.";
        }

        return RedirectToAction(nameof(Index));
    }
}
