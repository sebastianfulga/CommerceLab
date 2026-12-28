using System.Text;
using Azure.Storage.Blobs;
using Azure.Storage.Queues;
using CommerceLab.Application.Files;
using CommerceLab.Application.Messaging;
using CommerceLab.Infrastructure.Integrations.Azure;
using Microsoft.Extensions.Logging.Abstractions;

namespace CommerceLab.IntegrationTests;

/// <summary>
/// Runs against Azurite. Start it with "docker compose up azurite" and set
/// COMMERCELAB_TEST_STORAGE to "UseDevelopmentStorage=true". Skipped otherwise.
/// </summary>
public sealed class AzureStorageTests
{
    private static readonly string? ConnectionString = Environment.GetEnvironmentVariable("COMMERCELAB_TEST_STORAGE");

    private readonly string _queue = "test-" + Guid.NewGuid().ToString("N");

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Queue_messages_are_sent_peeked_and_handled()
    {
        StorageQueueMessageBus bus = CreateBus();
        await bus.SendAsync(_queue, ["first", "{\"second\":2}"], Token);

        Assert.Equal(["first", "{\"second\":2}"], await bus.PeekAsync(_queue, 10, Token));

        var received = new List<string>();
        Assert.Equal(2, await bus.ProcessAsync(_queue, 10, (body, _) => { received.Add(body); return Task.CompletedTask; }, Token));
        Assert.Equal(2, received.Count);
        Assert.Equal(0, (await bus.FindQueueAsync(_queue, Token))!.MessageCount);
    }

    [Fact]
    public async Task A_failed_message_stays_in_the_queue()
    {
        StorageQueueMessageBus bus = CreateBus();
        await bus.SendAsync(_queue, ["bad"], Token);

        Assert.Equal(0, await bus.ProcessAsync(_queue, 10, (_, _) => throw new InvalidOperationException(), Token));
        Assert.Equal(1, (await bus.FindQueueAsync(_queue, Token))!.MessageCount);
    }

    [Fact]
    public async Task Unknown_queues_and_oversized_messages_are_reported()
    {
        StorageQueueMessageBus bus = CreateBus();

        Assert.Null(await bus.FindQueueAsync(_queue, Token));
        await Assert.ThrowsAsync<QueueNotFoundException>(() => bus.PeekAsync(_queue, 1, Token));
        await Assert.ThrowsAsync<MessageTooLargeException>(() => bus.SendAsync(_queue, [new string('x', 70_000)], Token));
    }

    [Fact]
    public async Task Blobs_round_trip_and_are_never_overwritten()
    {
        Assert.SkipWhen(ConnectionString is null, "COMMERCELAB_TEST_STORAGE is not set.");
        var storage = new BlobFileStorage(new BlobServiceClient(ConnectionString));
        string name = Guid.NewGuid().ToString("N") + ".txt";

        Assert.True(await storage.TrySaveAsync(name, new MemoryStream(Encoding.UTF8.GetBytes("hello")), "text/plain", Token));
        Assert.False(await storage.TrySaveAsync(name, new MemoryStream(Encoding.UTF8.GetBytes("replaced")), "text/plain", Token));

        StoredFileContent? file = await storage.OpenAsync(name, Token);
        using var reader = new StreamReader(file!.Content);
        Assert.Equal(("hello", "text/plain"), (await reader.ReadToEndAsync(Token), file.ContentType));
        Assert.Contains(new StoredFile(name, 5), await storage.ListAsync(Token));
        Assert.Null(await storage.OpenAsync("missing.txt", Token));
    }

    private static StorageQueueMessageBus CreateBus()
    {
        Assert.SkipWhen(ConnectionString is null, "COMMERCELAB_TEST_STORAGE is not set.");
        var client = new QueueServiceClient(ConnectionString, new QueueClientOptions { MessageEncoding = QueueMessageEncoding.Base64 });
        return new StorageQueueMessageBus(client, TimeProvider.System, NullLogger<StorageQueueMessageBus>.Instance);
    }
}
