using CommerceLab.Application.Messaging;
using Microsoft.Extensions.Options;

namespace CommerceLab.Worker;

/// <summary>Empties the order queue, then waits before it looks again.</summary>
public sealed class OrderQueueWorker(
    IMessageBus messageBus, OrderPlacedHandler handler, IOptions<WorkerOptions> options, TimeProvider timeProvider,
    ILogger<OrderQueueWorker> logger) : BackgroundService
{
    private const int BatchSize = 16;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.Value.OrderPollingInterval, timeProvider);
        do
        {
            try
            {
                await messageBus.CreateQueueAsync(QueueNames.Orders, stoppingToken);
                while (await messageBus.ProcessAsync(QueueNames.Orders, BatchSize, handler.HandleAsync, stoppingToken) > 0)
                {
                    // More messages may be waiting.
                }
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Reading the order queue failed. Trying again later");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
