using Azure.Messaging.ServiceBus;
using Azure.Messaging.ServiceBus.Administration;
using CommerceLab.Application.Messaging;
using Microsoft.Extensions.Logging;

namespace CommerceLab.Infrastructure.Integrations.Azure;

public sealed class ServiceBusMessageBus(
    ServiceBusClient client, ServiceBusAdministrationClient administration, ILogger<ServiceBusMessageBus> logger) : IMessageBus
{
    private static readonly TimeSpan ReceiveWait = TimeSpan.FromSeconds(2);

    public async Task SendAsync(
        string queue, IReadOnlyCollection<string> messages, CancellationToken cancellationToken, DateTimeOffset? scheduledFor = null)
    {
        await using ServiceBusSender sender = client.CreateSender(queue);
        var pending = new Queue<ServiceBusMessage>(messages.Select(body =>
        {
            var message = new ServiceBusMessage(body);
            if (scheduledFor is { } time)
            {
                message.ScheduledEnqueueTime = time;
            }

            return message;
        }));

        await TranslateAsync(queue, async () =>
        {
            while (pending.Count > 0)
            {
                using ServiceBusMessageBatch batch = await sender.CreateMessageBatchAsync(cancellationToken);
                while (pending.TryPeek(out ServiceBusMessage? message) && batch.TryAddMessage(message))
                {
                    pending.Dequeue();
                }

                if (batch.Count == 0)
                {
                    throw new MessageTooLargeException("A message is too large for Azure Service Bus.");
                }

                await sender.SendMessagesAsync(batch, cancellationToken);
            }

            return true;
        });
    }

    public async Task<IReadOnlyList<string>> PeekAsync(string queue, int maxMessages, CancellationToken cancellationToken)
    {
        await using ServiceBusReceiver receiver = client.CreateReceiver(queue);
        IReadOnlyList<ServiceBusReceivedMessage> messages = await TranslateAsync(
            queue, () => receiver.PeekMessagesAsync(maxMessages, cancellationToken: cancellationToken));
        return [.. messages.Select(message => message.Body.ToString())];
    }

    public async Task<int> ProcessAsync(
        string queue, int maxMessages, Func<string, CancellationToken, Task> handler, CancellationToken cancellationToken)
    {
        await using ServiceBusReceiver receiver = client.CreateReceiver(queue);
        IReadOnlyList<ServiceBusReceivedMessage> messages = await TranslateAsync(
            queue, () => receiver.ReceiveMessagesAsync(maxMessages, ReceiveWait, cancellationToken));

        int handled = 0;
        foreach (ServiceBusReceivedMessage message in messages)
        {
            try
            {
                await handler(message.Body.ToString(), cancellationToken);
                await receiver.CompleteMessageAsync(message, cancellationToken);
                handled++;
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                // Service Bus moves a message to the dead-letter queue after too many deliveries.
                logger.LogError(exception, "Message {MessageId} from {Queue} failed", message.MessageId, queue);
                await receiver.AbandonMessageAsync(message, cancellationToken: cancellationToken);
            }
        }

        return handled;
    }

    public async Task CreateQueueAsync(string queue, CancellationToken cancellationToken)
    {
        try
        {
            await administration.CreateQueueAsync(
                new CreateQueueOptions(queue)
                {
                    DefaultMessageTimeToLive = TimeSpan.FromDays(2),
                    DeadLetteringOnMessageExpiration = true,
                    LockDuration = TimeSpan.FromSeconds(45),
                    MaxDeliveryCount = 8,
                },
                cancellationToken);
        }
        catch (ServiceBusException exception) when (exception.Reason == ServiceBusFailureReason.MessagingEntityAlreadyExists)
        {
            // Creating a queue is idempotent.
        }
    }

    public async Task<QueueInfo?> FindQueueAsync(string queue, CancellationToken cancellationToken)
    {
        try
        {
            QueueRuntimeProperties properties = await administration.GetQueueRuntimePropertiesAsync(queue, cancellationToken);
            return new QueueInfo(properties.Name, properties.ActiveMessageCount);
        }
        catch (ServiceBusException exception) when (exception.Reason == ServiceBusFailureReason.MessagingEntityNotFound)
        {
            return null;
        }
    }

    private static async Task<T> TranslateAsync<T>(string queue, Func<Task<T>> action)
    {
        try
        {
            return await action();
        }
        catch (ServiceBusException exception) when (exception.Reason == ServiceBusFailureReason.MessagingEntityNotFound)
        {
            throw new QueueNotFoundException(queue, exception);
        }
    }
}
