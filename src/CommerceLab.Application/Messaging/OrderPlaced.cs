using System.Text.Json;
using System.Text.RegularExpressions;

namespace CommerceLab.Application.Messaging;

public static partial class QueueNames
{
    public const string Orders = "orders";

    /// <summary>The naming rule of Azure Storage Queues, which Service Bus accepts too.</summary>
    public static bool IsValid(string name) => Pattern().IsMatch(name);

    [GeneratedRegex(@"\A(?=.{3,50}\z)[a-z0-9]+(-[a-z0-9]+)*\z")]
    private static partial Regex Pattern();
}

/// <summary>Announces a paid order. It holds no personal data: consumers look the order up by id.</summary>
public sealed record OrderPlaced(Guid OrderId, decimal Total, DateTimeOffset PlacedAt)
{
    public string ToJson() => JsonSerializer.Serialize(this, JsonSerializerOptions.Web);

    public static OrderPlaced FromJson(string json) =>
        JsonSerializer.Deserialize<OrderPlaced>(json, JsonSerializerOptions.Web)
        ?? throw new JsonException("The message is empty.");
}
