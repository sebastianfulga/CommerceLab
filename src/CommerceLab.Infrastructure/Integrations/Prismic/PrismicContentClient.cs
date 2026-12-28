using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CommerceLab.Application.Content;

namespace CommerceLab.Infrastructure.Integrations.Prismic;

public sealed class PrismicContentClient(HttpClient http, PrismicOptions options) : IContentClient
{
    public async Task<ContentDocument?> FindAsync(string type, string uid, CancellationToken cancellationToken)
    {
        if (!ContentIdentifier.IsValid(type) || !ContentIdentifier.IsValid(uid))
        {
            return null;
        }

        string token = string.IsNullOrEmpty(options.AccessToken)
            ? ""
            : "&access_token=" + Uri.EscapeDataString(options.AccessToken);

        // Every query names a "ref", the published version of the repository.
        JsonElement repository = await GetAsync("?" + token.TrimStart('&'), cancellationToken);
        string reference = repository.GetProperty("refs").EnumerateArray()
            .First(item => item.TryGetProperty("isMasterRef", out JsonElement isMaster) && isMaster.GetBoolean())
            .GetProperty("ref").GetString()!;

        string query = Uri.EscapeDataString($"[[at(my.{type}.uid,\"{uid}\")]]");
        JsonElement response = await GetAsync(
            $"documents/search?ref={Uri.EscapeDataString(reference)}&q={query}&pageSize=1{token}", cancellationToken);

        foreach (JsonElement document in response.GetProperty("results").EnumerateArray())
        {
            JsonElement data = document.GetProperty("data");
            string title = string.Join(" ", ReadText(data, "title"));
            return new ContentDocument(type, uid, title.Length > 0 ? title : uid, [.. ReadText(data, "body")]);
        }

        return null;
    }

    private async Task<JsonElement> GetAsync(string path, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await http.GetAsync(new Uri(path, UriKind.Relative), cancellationToken);
        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            throw new HttpRequestException("Prismic refused the access token.", null, response.StatusCode);
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
    }

    /// <summary>Reads a field that is either plain text or rich text, which is a list of blocks with a "text" property.</summary>
    private static IEnumerable<string> ReadText(JsonElement data, string field)
    {
        if (!data.TryGetProperty(field, out JsonElement value))
        {
            yield break;
        }

        if (value.ValueKind == JsonValueKind.String)
        {
            yield return value.GetString()!;
        }
        else if (value.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement block in value.EnumerateArray())
            {
                if (block.ValueKind == JsonValueKind.Object
                    && block.TryGetProperty("text", out JsonElement text)
                    && text.GetString() is { Length: > 0 } paragraph)
                {
                    yield return paragraph;
                }
            }
        }
    }
}
