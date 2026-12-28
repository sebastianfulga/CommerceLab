using System.Globalization;

namespace CommerceLab.Infrastructure.Integrations.Algolia;

/// <summary>Builds an Algolia filter expression. Values are quoted and escaped, so they cannot add conditions.</summary>
public sealed class AlgoliaFilter
{
    private readonly List<string> _conditions = [];

    public AlgoliaFilter WhereEquals(string attribute, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            string escaped = value.Trim()
                .Replace("\\", "\\\\", StringComparison.Ordinal)
                .Replace("\"", "\\\"", StringComparison.Ordinal);
            _conditions.Add($"{attribute}:\"{escaped}\"");
        }

        return this;
    }

    public AlgoliaFilter WhereTrue(string attribute, bool apply)
    {
        if (apply)
        {
            _conditions.Add($"{attribute}:true");
        }

        return this;
    }

    public AlgoliaFilter WhereBetween(string attribute, decimal? minimum, decimal? maximum)
    {
        if (minimum is { } min)
        {
            _conditions.Add(string.Create(CultureInfo.InvariantCulture, $"{attribute} >= {min}"));
        }

        if (maximum is { } max)
        {
            _conditions.Add(string.Create(CultureInfo.InvariantCulture, $"{attribute} <= {max}"));
        }

        return this;
    }

    public override string ToString() => string.Join(" AND ", _conditions);
}
