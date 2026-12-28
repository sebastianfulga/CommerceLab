using System.Collections.Concurrent;
using CommerceLab.Application.Messaging;
using Microsoft.Extensions.Logging;

namespace CommerceLab.Infrastructure.Integrations.Local;

/// <summary>Queues in the memory of this process. Other processes, such as the worker, do not see them.</summary>
public sealed class LocalMessageBus(TimeProvider timeProvider, ILogger<LocalMessageBus> logger) : IMessageBus
{
    private const int MaxDeliveries = 5;
    private const string PoisonSuffix = "-poison";

    private readonly ConcurrentDictionary<string, List<Entry>> _queues = new();

    public Task SendAsync(
        string queue, IReadOnlyCollection<string> messages, CancellationToken cancellationToken, DateTimeOffset? scheduledFor = null)
    {
        List<Entry> entries = _queues.GetOrAdd(queue, _ => []);
        lock (entries)
        {
            entries.AddRange(messages.Select(body => new Entry(body, scheduledFor ?? DateTimeOffset.MinValue)));
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<string>> PeekAsync(string queue, int maxMessages, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<string>>([.. Visible(queue, maxMessages, take: false).Select(entry => entry.Body)]);

    public async Task<int> ProcessAsync(
        string queue, int maxMessages, Func<string, CancellationToken, Task> handler, CancellationToken cancellationToken)
    {
        int handled = 0;
        foreach (Entry entry in Visible(queue, maxMessages, take: true))
        {
            try
            {
                await handler(entry.Body, cancellationToken);
                handled++;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "A message from {Queue} failed", queue);
                entry.Deliveries++;
                List<Entry> target = _queues.GetOrAdd(entry.Deliveries < MaxDeliveries ? queue : queue + PoisonSuffix, _ => []);
                lock (target)
                {
                    target.Add(entry);
                }
            }
        }

        return handled;
    }

    public Task CreateQueueAsync(string queue, CancellationToken cancellationToken)
    {
        _queues.TryAdd(queue, []);
        return Task.CompletedTask;
    }

    public Task<QueueInfo?> FindQueueAsync(string queue, CancellationToken cancellationToken)
    {
        if (!_queues.TryGetValue(queue, out List<Entry>? entries))
        {
            return Task.FromResult<QueueInfo?>(null);
        }

        lock (entries)
        {
            return Task.FromResult<QueueInfo?>(new QueueInfo(queue, entries.Count));
        }
    }

    private List<Entry> Visible(string queue, int maxMessages, bool take)
    {
        if (!_queues.TryGetValue(queue, out List<Entry>? entries))
        {
            throw new QueueNotFoundException(queue);
        }

        lock (entries)
        {
            DateTimeOffset now = timeProvider.GetUtcNow();
            List<Entry> visible = [.. entries.Where(entry => entry.VisibleFrom <= now).Take(maxMessages)];
            if (take)
            {
                entries.RemoveAll(visible.Contains);
            }

            return visible;
        }
    }

    private sealed class Entry(string body, DateTimeOffset visibleFrom)
    {
        public string Body { get; } = body;

        public DateTimeOffset VisibleFrom { get; } = visibleFrom;

        public int Deliveries { get; set; }
    }
}
