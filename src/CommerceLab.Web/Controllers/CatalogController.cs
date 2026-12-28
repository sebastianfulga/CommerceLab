using CommerceLab.Application.Search;
using CommerceLab.Web.Models;
using Microsoft.AspNetCore.Mvc;

namespace CommerceLab.Web.Controllers;

public sealed class CatalogController(IProductSearch search) : Controller
{
    public async Task<IActionResult> Index(CatalogFilter filter, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest();
        }

        ProductSearchResult result = await search.SearchAsync(
            new ProductSearchQuery
            {
                Text = filter.Text,
                Category = filter.Category,
                Brand = filter.Brand,
                NewArrivalsOnly = filter.New,
                Sort = filter.Sort,
                Page = filter.PageNumber,
            },
            cancellationToken);
        return View(new CatalogViewModel(filter, result));
    }
}
