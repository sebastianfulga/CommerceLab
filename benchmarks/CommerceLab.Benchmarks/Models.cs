namespace CommerceLab.Benchmarks;

public sealed class ShopperEntity
{
    public int Id { get; set; }

    public string FirstName { get; set; } = "";

    public string LastName { get; set; } = "";

    public string Email { get; set; } = "";
}

public sealed class AddressEntity
{
    public string Street { get; set; } = "";

    public string City { get; set; } = "";
}

public sealed class ShopperModel
{
    public int Id { get; set; }

    public string FullName { get; set; } = "";

    public string Email { get; set; } = "";

    public string? Street { get; set; }

    public string? City { get; set; }
}
