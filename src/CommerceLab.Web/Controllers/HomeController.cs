using System.Diagnostics;
using CommerceLab.Application.Integrations;
using CommerceLab.Application.Search;
using CommerceLab.Web.Models;
using Microsoft.AspNetCore.Mvc;

namespace CommerceLab.Web.Controllers;

public sealed class HomeController(IProductSearch search, IReadOnlyList<IntegrationStatus> integrations) : Controller
{
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        ProductSearchResult bestSellers = await search.SearchAsync(
            new ProductSearchQuery { Sort = ProductSort.BestSelling, PageSize = 4 }, cancellationToken);
        return View(new HomeViewModel(bestSellers.Items, integrations));
    }

    public IActionResult Privacy() => View();

    [IgnoreAntiforgeryToken]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error(int? status) =>
        View(new ErrorViewModel(status, Activity.Current?.Id ?? HttpContext.TraceIdentifier));
}
