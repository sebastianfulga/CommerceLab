using CommerceLab.Application.Carts;

namespace CommerceLab.Web;

/// <summary>Remembers the cart of this browser. Scripts cannot read the cookie.</summary>
public sealed class CartCookie(IHttpContextAccessor accessor, CartService carts)
{
    private const string Name = "commercelab.cart";

    private HttpContext Context => accessor.HttpContext!;

    public Guid? Id => Guid.TryParse(Context.Request.Cookies[Name], out Guid id) ? id : null;

    public async Task<CartDto?> FindCartAsync(CancellationToken cancellationToken) =>
        Id is { } id ? await carts.FindAsync(id, cancellationToken) : null;

    /// <summary>Returns the current cart, or starts one when there is none or when it has expired.</summary>
    public async Task<Guid> GetOrCreateCartIdAsync(CancellationToken cancellationToken)
    {
        if (await FindCartAsync(cancellationToken) is { } existing)
        {
            return existing.Id;
        }

        CartDto created = await carts.CreateAsync(cancellationToken);
        Context.Response.Cookies.Append(Name, created.Id.ToString(), new CookieOptions
        {
            HttpOnly = true,
            IsEssential = true,
            SameSite = SameSiteMode.Lax,
            Secure = Context.Request.IsHttps,
            MaxAge = TimeSpan.FromDays(7),
        });
        return created.Id;
    }

    public void Clear() => Context.Response.Cookies.Delete(Name);
}
