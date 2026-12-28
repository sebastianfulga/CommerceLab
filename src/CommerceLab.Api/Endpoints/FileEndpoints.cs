using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using CommerceLab.Application.Files;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace CommerceLab.Api.Endpoints;

internal static partial class FileEndpoints
{
    private const long MaxFileSize = 10 * 1024 * 1024;
    private const string DefaultContentType = "application/octet-stream";

    public static void MapFileEndpoints(this RouteGroupBuilder api)
    {
        RouteGroupBuilder files = api.MapGroup("/files").WithTags("Files");
        files.MapGet("/", ListAsync).WithSummary("List files");
        files.MapGet("/{name}", DownloadAsync).WithSummary("Download a file");

        // The API key travels in a header, which a browser never adds by itself, so there is no forgery to guard against.
        files.MapPost("/", UploadAsync).WithSummary("Upload a file of at most 10 MB")
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(MaxFileSize + 4096));
    }

    private static async Task<Ok<IReadOnlyList<StoredFile>>> ListAsync(IFileStorage storage, CancellationToken cancellationToken) =>
        TypedResults.Ok(await storage.ListAsync(cancellationToken));

    private static async Task<Results<FileStreamHttpResult, NotFound>> DownloadAsync(
        string name, IFileStorage storage, CancellationToken cancellationToken)
    {
        if (!FileName().IsMatch(name) || await storage.OpenAsync(name, cancellationToken) is not { } file)
        {
            return TypedResults.NotFound();
        }

        // Passing a download name makes browsers save the file instead of showing it.
        return TypedResults.Stream(file.Content, file.ContentType, name);
    }

    private static async Task<Results<Created, Conflict, ProblemHttpResult>> UploadAsync(
        IFormFile file, IFileStorage storage, CancellationToken cancellationToken)
    {
        if (!FileName().IsMatch(file.FileName))
        {
            return TypedResults.Problem(
                "File names use letters, digits, dots, hyphens and underscores, and start with a letter or a digit.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        if (file.Length is 0 or > MaxFileSize)
        {
            return TypedResults.Problem("The file is empty or larger than 10 MB.", statusCode: StatusCodes.Status400BadRequest);
        }

        string contentType = MediaTypeHeaderValue.TryParse(file.ContentType, out _) ? file.ContentType : DefaultContentType;
        await using Stream content = file.OpenReadStream();
        return await storage.TrySaveAsync(file.FileName, content, contentType, cancellationToken)
            ? TypedResults.Created($"/api/files/{file.FileName}")
            : TypedResults.Conflict();
    }

    [GeneratedRegex(@"\A[A-Za-z0-9][A-Za-z0-9._-]{0,127}\z")]
    private static partial Regex FileName();
}
