namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;

/// <summary>
/// The currencies the plugin charges in. Checkout.com takes an amount in minor units as a whole number, which is what the
/// host holds, so no conversion happens: the list is limited to currencies whose minor unit is the same for the host and for
/// Checkout.com, the two-decimal currencies and the whole-unit yen and won.
/// </summary>
internal static class CheckoutComCurrencies
{
    /// <summary>The currencies offered.</summary>
    private static readonly CheckoutComCurrency[] Supported =
    [
        new("AED", "784"),
        new("AUD", "036"),
        new("BGN", "975"),
        new("BRL", "986"),
        new("CAD", "124"),
        new("CHF", "756"),
        new("CNY", "156"),
        new("CZK", "203"),
        new("DKK", "208"),
        new("EUR", "978"),
        new("GBP", "826"),
        new("HKD", "344"),
        new("HUF", "348"),
        new("ILS", "376"),
        new("INR", "356"),
        new("JPY", "392"),
        new("KRW", "410"),
        new("MXN", "484"),
        new("MYR", "458"),
        new("NOK", "578"),
        new("NZD", "554"),
        new("PHP", "608"),
        new("PLN", "985"),
        new("QAR", "634"),
        new("RON", "946"),
        new("SAR", "682"),
        new("SEK", "752"),
        new("SGD", "702"),
        new("THB", "764"),
        new("TRY", "949"),
        new("USD", "840"),
        new("ZAR", "710"),
    ];

    /// <summary>Finds a currency by its alphabetic code.</summary>
    /// <param name="alpha">The code, in any case; may be <see langword="null"/>.</param>
    /// <returns>The currency, or <see langword="null"/> when the plugin does not charge in it.</returns>
    public static CheckoutComCurrency? FromAlpha(string? alpha)
    {
        return Supported.FirstOrDefault(c => string.Equals(c.Alpha, alpha, StringComparison.OrdinalIgnoreCase));
    }
}
