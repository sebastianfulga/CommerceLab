using CommerceLab.Application.Messaging;
using CommerceLab.Infrastructure.Integrations.Local;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace CommerceLab.UnitTests;

public sealed class LocalMessageBusTests
{
    private readonly FakeTimeProvider _time = new();
    private readonly LocalMessageBus _bus;

    public LocalMessageBusTests() => _bus = new LocalMessageBus(_time, NullLogger<LocalMessageBus>.Instance);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Handled_messages_are_removed()
    {
        await _bus.SendAsync("test", ["a", "b"], Token);
        var received = new List<string>();

        int handled = await _bus.ProcessAsync("test", 10, (body, _) => { received.Add(body); return Task.CompletedTask; }, Token);

        Assert.Equal(2, handled);
        Assert.Equal(["a", "b"], received);
        Assert.Equal(0, (await _bus.FindQueueAsync("test", Token))!.MessageCount);
    }

    [Fact]
    public async Task Scheduled_messages_wait()
    {
        await _bus.SendAsync("test", ["later"], Token, _time.GetUtcNow().AddMinutes(5));
        Assert.Empty(await _bus.PeekAsync("test", 10, Token));

        _time.Advance(TimeSpan.FromMinutes(5));
        Assert.Single(await _bus.PeekAsync("test", 10, Token));
    }

    [Fact]
    public async Task A_message_that_keeps_failing_is_set_aside()
    {
        await _bus.SendAsync("test", ["bad"], Token);

        for (int attempt = 0; attempt < 5; attempt++)
        {
            Assert.Equal(0, await _bus.ProcessAsync("test", 10, (_, _) => throw new InvalidOperationException(), Token));
        }

        Assert.Empty(await _bus.PeekAsync("test", 10, Token));
        Assert.Single(await _bus.PeekAsync("test-poison", 10, Token));
    }

    [Fact]
    public async Task An_unknown_queue_is_reported()
    {
        Assert.Null(await _bus.FindQueueAsync("missing", Token));
        await Assert.ThrowsAsync<QueueNotFoundException>(() => _bus.PeekAsync("missing", 1, Token));
    }

    [Theory]
    [InlineData("orders", true)]
    [InlineData("my-queue-2", true)]
    [InlineData("ab", false)]
    [InlineData("Orders", false)]
    [InlineData("a--b", false)]
    [InlineData("-abc", false)]
    [InlineData("../etc", false)]
    public void Queue_names_are_checked(string name, bool isValid) => Assert.Equal(isValid, QueueNames.IsValid(name));
}
