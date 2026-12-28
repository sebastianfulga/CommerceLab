using CommerceLab.Application.Messaging;
using Microsoft.AspNetCore.Diagnostics;

namespace CommerceLab.Api;

/// <summary>Turns messaging errors that the caller can fix into client errors.</summary>
internal sealed class MessagingExceptionHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        int? status = exception switch
        {
            QueueNotFoundException => StatusCodes.Status404NotFound,
            MessageTooLargeException => StatusCodes.Status413PayloadTooLarge,
            _ => null,
        };

        if (status is null)
        {
            return false;
        }

        httpContext.Response.StatusCode = status.Value;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = { Status = status, Detail = exception.Message },
        });
    }
}
