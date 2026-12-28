using CommerceLab.Application.Catalog;
using Microsoft.Extensions.Options;

namespace CommerceLab.Worker;

/// <summary>Pushes the catalog to the search provider at start-up and then at a fixed interval.</summary>
public sealed class CatalogSyncWorker(
    IServiceScopeFactory scopes, IOptions<WorkerOptions> options, TimeProvider timeProvider,
    ILogger<CatalogSyncWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.Value.CatalogSyncInterval, timeProvider);
        do
        {
            try
            {
                await using AsyncServiceScope scope = scopes.CreateAsyncScope();
                CatalogRefreshResult result = await scope.ServiceProvider
                    .GetRequiredService<CatalogService>().RefreshAsync(stoppingToken);
                logger.LogInformation("Synced {Products} products and {Customers} customers", result.Products, result.Customers);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(exception, "The catalog sync failed. Trying again later");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
