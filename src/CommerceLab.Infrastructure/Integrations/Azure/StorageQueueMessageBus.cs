using System.Collections.Concurrent;
using Azure;
using Azure.Storage.Queues;
using Azure.Storage.Queues.Models;
using CommerceLab.Application.Messaging;
using Microsoft.Extensions.Logging;

namespace CommerceLab.Infrastructure.Integrations.Azure;

/// <summary>Messaging on Azure Storage Queues. Unlike Service Bus, it also works with the Azurite emulator.</summary>
public sealed class StorageQueueMessageBus(
    QueueServiceClient client, TimeProvider timeProvider, ILogger<StorageQueueMessageBus> logger) : IMessageBus
{
    private const int MaxDeliveries = 5;
    private const int MaxMessagesPerRequest = 32;
    private const string PoisonSuffix = "-poison";

    // Doubles as the wait before a failed message is delivered again.
    private static readonly TimeSpan ProcessingTimeout = TimeSpan.FromSeconds(45);

    private readonly ConcurrentDictionary<string, bool> _existingQueues = new();

    public async Task SendAsync(
        string queue, IReadOnlyCollection<string> messages, CancellationToken cancellationToken, DateTimeOffset? scheduledFor = null)
    {
        await CreateQueueAsync(queue, cancellationToken);

        TimeSpan? delay = scheduledFor - timeProvider.GetUtcNow();
        QueueClient target = client.GetQueueClient(queue);
        foreach (string message in messages)
        {
            try
            {
                await target.SendMessageAsync(message, delay > TimeSpan.Zero ? delay : null, cancellationToken: cancellationToken);
            }
            catch (RequestFailedException exception) when (exception.Status == 413 || exception.ErrorCode == "RequestBodyTooLarge")
            {
                throw new MessageTooLargeException("A message is too large for Azure Storage Queues.");
            }
        }
    }

    public async Task<IReadOnlyList<string>> PeekAsync(string queue, int maxMessages, CancellationToken cancellationToken)
    {
        PeekedMessage[] messages = await TranslateAsync(queue, async () =>
            (await client.GetQueueClient(queue).PeekMessagesAsync(Limit(maxMessages), cancellationToken)).Value);
        return [.. messages.Select(message => message.MessageText)];
    }

    public async Task<int> ProcessAsync(
        string queue, int maxMessages, Func<string, CancellationToken, Task> handler, CancellationToken cancellationToken)
    {
        QueueClient source = client.GetQueueClient(queue);
        QueueMessage[] messages = await TranslateAsync(queue, async () =>
            (await source.ReceiveMessagesAsync(Limit(maxMessages), ProcessingTimeout, cancellationToken)).Value);

        int handled = 0;
        foreach (QueueMessage message in messages)
        {
            try
            {
                await handler(message.MessageText, cancellationToken);
                handled++;
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Message {MessageId} from {Queue} failed", message.MessageId, queue);
                if (message.DequeueCount < MaxDeliveries)
                {
                    continue;
                }

                // Set a message that keeps failing aside, so that it does not block the queue.
                await SendAsync(queue + PoisonSuffix, [message.MessageText], cancellationToken);
            }

            await source.DeleteMessageAsync(message.MessageId, message.PopReceipt, cancellationToken);
        }

        return handled;
    }

    public async Task CreateQueueAsync(string queue, CancellationToken cancellationToken)
    {
        if (!_existingQueues.ContainsKey(queue))
        {
            await client.GetQueueClient(queue).CreateIfNotExistsAsync(cancellationToken: cancellationToken);
            _existingQueues.TryAdd(queue, true);
        }
    }

    public async Task<QueueInfo?> FindQueueAsync(string queue, CancellationToken cancellationToken)
    {
        QueueClient target = client.GetQueueClient(queue);
        if (!await target.ExistsAsync(cancellationToken))
        {
            return null;
        }

        QueueProperties properties = await target.GetPropertiesAsync(cancellationToken);
        return new QueueInfo(queue, properties.ApproximateMessagesCountLong);
    }

    private static int Limit(int maxMessages) => Math.Clamp(maxMessages, 1, MaxMessagesPerRequest);

    private static async Task<T> TranslateAsync<T>(string queue, Func<Task<T>> action)
    {
        try
        {
            return await action();
        }
        catch (RequestFailedException exception) when (exception.ErrorCode == QueueErrorCode.QueueNotFound)
        {
            throw new QueueNotFoundException(queue, exception);
        }
    }
}
