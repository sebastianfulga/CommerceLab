namespace CommerceLab.Infrastructure.Integrations;

public sealed record AlgoliaOptions
{
    public string ApplicationId { get; init; } = "";

    public string ApiKey { get; init; } = "";

    /// <summary>Separates environments that share one Algolia application, for example "dev" or "prod".</summary>
    public string IndexPrefix { get; init; } = "commercelab";
}

public sealed record BraintreeOptions
{
    public string Environment { get; init; } = "";

    public string MerchantId { get; init; } = "";

    public string PublicKey { get; init; } = "";

    public string PrivateKey { get; init; } = "";
}

public sealed record AvalaraOptions
{
    /// <summary>"Sandbox" or "Production".</summary>
    public string Environment { get; init; } = "";

    public string AccountId { get; init; } = "";

    public string LicenseKey { get; init; } = "";
}

public sealed record PrismicOptions
{
    public string Repository { get; init; } = "";

    /// <summary>Only needed for a private repository.</summary>
    public string? AccessToken { get; init; }
}
