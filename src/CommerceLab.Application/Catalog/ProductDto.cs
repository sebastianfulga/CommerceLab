namespace CommerceLab.Application.Catalog;

public sealed record ProductDto(
    int Id,
    string Sku,
    string Name,
    string Description,
    string Brand,
    string Category,
    string Color,
    string ColorHex,
    decimal Price,
    bool IsNewArrival);
