using CommerceLab.Application.Content;
using Microsoft.AspNetCore.Mvc;

namespace CommerceLab.Web.Controllers;

public sealed class ContentController(IContentClient content) : Controller
{
    public async Task<IActionResult> Show(string uid, CancellationToken cancellationToken) =>
        ContentIdentifier.IsValid(uid) && await content.FindAsync("page", uid, cancellationToken) is { } document
            ? View(document)
            : NotFound();
}
