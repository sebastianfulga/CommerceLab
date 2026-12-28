using System.Text.RegularExpressions;

namespace CommerceLab.Application.Content;

/// <summary>Reads pages from the content management system.</summary>
public interface IContentClient
{
    /// <returns>Null when there is no such document.</returns>
    Task<ContentDocument?> FindAsync(string type, string uid, CancellationToken cancellationToken);
}

public sealed record ContentDocument(string Type, string Uid, string Title, IReadOnlyList<string> Paragraphs);

public static partial class ContentIdentifier
{
    /// <summary>
    /// Types and uids end up inside a query, so only the characters the content system allows are accepted.
    /// </summary>
    public static bool IsValid(string? value) => value is not null && Pattern().IsMatch(value);

    [GeneratedRegex(@"\A[a-z0-9][a-z0-9_-]{0,99}\z")]
    private static partial Regex Pattern();
}
