using System.ComponentModel.DataAnnotations;
using CommerceLab.Application.Messaging;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CommerceLab.Api.Endpoints;

/// <param name="Messages">Message bodies, at most 100 per call.</param>
/// <param name="DelaySeconds">Keeps the messages hidden for this long. Storage queues allow at most seven days.</param>
public sealed record SendMessagesRequest(
    [Required, MinLength(1), MaxLength(100)] IReadOnlyList<string> Messages,
    [Range(0, 604_800)] int DelaySeconds = 0);

internal static class QueueEndpoints
{
    public static void MapQueueEndpoints(this RouteGroupBuilder api)
    {
        RouteGroupBuilder queues = api.MapGroup("/queues/{queue}").WithTags("Queues");
        queues.AddEndpointFilter(async (context, next) =>
            QueueNames.IsValid((string)context.HttpContext.GetRouteValue("queue")!)
                ? await next(context)
                : TypedResults.Problem(
                    "Queue names use lower-case letters, digits and single hyphens, 3 to 50 characters.",
                    statusCode: StatusCodes.Status400BadRequest));

        queues.MapPut("/", CreateAsync).WithSummary("Create a queue");
        queues.MapGet("/", FindAsync).WithSummary("Get the number of waiting messages");
        queues.MapPost("/messages", SendAsync).WithSummary("Send messages now or later");
        queues.MapGet("/messages", PeekAsync).WithSummary("Read messages without removing them");
    }

    private static async Task<NoContent> CreateAsync(string queue, IMessageBus bus, CancellationToken cancellationToken)
    {
        await bus.CreateQueueAsync(queue, cancellationToken);
        return TypedResults.NoContent();
    }

    private static async Task<Results<Ok<QueueInfo>, NotFound>> FindAsync(
        string queue, IMessageBus bus, CancellationToken cancellationToken) =>
        await bus.FindQueueAsync(queue, cancellationToken) is { } info ? TypedResults.Ok(info) : TypedResults.NotFound();

    private static async Task<Accepted> SendAsync(
        string queue, SendMessagesRequest request, IMessageBus bus, TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        DateTimeOffset? scheduledFor = request.DelaySeconds > 0
            ? timeProvider.GetUtcNow().AddSeconds(request.DelaySeconds)
            : null;
        await bus.SendAsync(queue, request.Messages, cancellationToken, scheduledFor);
        return TypedResults.Accepted((string?)null);
    }

    private static async Task<Ok<IReadOnlyList<string>>> PeekAsync(
        string queue, IMessageBus bus, CancellationToken cancellationToken, [Range(1, 32)] int max = 10) =>
        TypedResults.Ok(await bus.PeekAsync(queue, max, cancellationToken));
}
