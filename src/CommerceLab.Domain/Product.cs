namespace CommerceLab.Domain;

public sealed class Product
{
    public int Id { get; set; }

    public required string Sku { get; set; }

    public required string Name { get; set; }

    public required string Description { get; set; }

    public required string Brand { get; set; }

    public required string Category { get; set; }

    public required string Color { get; set; }

    /// <summary>Swatch shown in the shop, as <c>#RRGGBB</c>.</summary>
    public required string ColorHex { get; set; }

    public decimal Price { get; set; }

    public bool IsNewArrival { get; set; }

    /// <summary>Units sold. Drives the best-selling sort order.</summary>
    public int OrderCount { get; set; }
}
