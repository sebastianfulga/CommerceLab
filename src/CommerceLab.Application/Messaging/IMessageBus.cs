namespace CommerceLab.Application.Messaging;

public interface IMessageBus
{
    /// <param name="scheduledFor">When set, the messages stay hidden until then.</param>
    Task SendAsync(
        string queue, IReadOnlyCollection<string> messages, CancellationToken cancellationToken, DateTimeOffset? scheduledFor = null);

    /// <summary>Reads messages without removing them.</summary>
    Task<IReadOnlyList<string>> PeekAsync(string queue, int maxMessages, CancellationToken cancellationToken);

    /// <summary>
    /// Hands waiting messages to <paramref name="handler"/>. A message is removed only after its handler succeeded;
    /// otherwise it is delivered again.
    /// </summary>
    /// <returns>The number of messages handled.</returns>
    Task<int> ProcessAsync(
        string queue, int maxMessages, Func<string, CancellationToken, Task> handler, CancellationToken cancellationToken);

    Task CreateQueueAsync(string queue, CancellationToken cancellationToken);

    /// <returns>Null when the queue does not exist.</returns>
    Task<QueueInfo?> FindQueueAsync(string queue, CancellationToken cancellationToken);
}

public sealed record QueueInfo(string Name, long MessageCount);

public sealed class MessageTooLargeException(string message) : Exception(message);

public sealed class QueueNotFoundException(string queue, Exception? innerException = null)
    : Exception($"The queue '{queue}' does not exist.", innerException);
