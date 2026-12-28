using System.Globalization;

namespace CommerceLab.Web;

internal static class Money
{
    private static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("en-US");

    /// <summary>Prices are in US dollars, whatever the language of the server is.</summary>
    public static string Format(decimal amount) => amount.ToString("C2", Culture);
}
