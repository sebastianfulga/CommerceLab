using System.Text.Json;
using Microsoft.AspNetCore.Http;

namespace CommerceLab.Functions;

internal static class JsonBody
{
    /// <summary>Reads the body whatever its content type is, as these functions always did.</summary>
    /// <returns>Null when the body is empty or is not valid JSON.</returns>
    public static async Task<T?> TryReadAsync<T>(HttpRequest request)
        where T : class
    {
        try
        {
            return await JsonSerializer.DeserializeAsync<T>(
                request.Body, JsonSerializerOptions.Web, request.HttpContext.RequestAborted);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
