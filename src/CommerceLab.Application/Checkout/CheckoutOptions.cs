namespace CommerceLab.Application.Checkout;

public sealed class CheckoutOptions
{
    public const string SectionName = "Checkout";

    /// <summary>Flat rate for the sample, for example 0.08 for 8%.</summary>
    public decimal TaxRate { get; set; }
}
