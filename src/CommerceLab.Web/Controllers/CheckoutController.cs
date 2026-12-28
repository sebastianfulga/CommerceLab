using CommerceLab.Application.Carts;
using CommerceLab.Application.Checkout;
using CommerceLab.Domain;
using CommerceLab.Web.Models;
using Microsoft.AspNetCore.Mvc;

namespace CommerceLab.Web.Controllers;

public sealed class CheckoutController(CartCookie cookie, CheckoutService checkout, IOrderRepository orders) : Controller
{
    public async Task<IActionResult> Index(CancellationToken cancellationToken) =>
        await cookie.FindCartAsync(cancellationToken) is { Lines.Count: > 0 } cart
            ? View(new CheckoutViewModel(new CheckoutForm(), cart))
            : RedirectToAction("Index", "Cart");

    [HttpPost]
    public async Task<IActionResult> Index([Bind(Prefix = "Form")] CheckoutForm form, CancellationToken cancellationToken)
    {
        if (await cookie.FindCartAsync(cancellationToken) is not { Lines.Count: > 0 } cart)
        {
            return RedirectToAction("Index", "Cart");
        }

        if (!ModelState.IsValid)
        {
            return View(new CheckoutViewModel(form, cart));
        }

        CheckoutResult result = await checkout.PlaceOrderAsync(cart.Id, form.ToRequest(), cancellationToken);
        switch (result.Outcome)
        {
            case CheckoutOutcome.Placed:
                cookie.Clear();
                return RedirectToAction(nameof(Confirmation), new { id = result.Order!.Id });

            case CheckoutOutcome.PaymentUnconfirmed:
                // Paying again could charge twice, so the customer leaves this cart.
                cookie.Clear();
                return RedirectToAction(nameof(Confirmation), new { id = result.Order!.Id });

            case CheckoutOutcome.EmptyCart:
                return RedirectToAction("Index", "Cart");

            case CheckoutOutcome.AlreadySubmitted:
                ModelState.AddModelError("", "This cart was already submitted.");
                break;

            default:
                foreach (string message in result.Messages ?? [])
                {
                    ModelState.AddModelError("", message);
                }

                break;
        }

        return View(new CheckoutViewModel(form, cart));
    }

    // The page shows no personal data, because the link is all that protects it.
    public async Task<IActionResult> Confirmation(Guid id, CancellationToken cancellationToken) =>
        await orders.FindAsync(id, cancellationToken) is { } order ? View(order) : NotFound();
}
