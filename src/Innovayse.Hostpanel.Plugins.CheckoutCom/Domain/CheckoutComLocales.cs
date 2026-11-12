namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;

/// <summary>
/// Maps the language the host asks for to the <c>locale</c> a hosted payments page accepts. Checkout.com accepts a
/// fixed list of locales (for example <c>de-DE</c>), so a language with no entry here, such as Russian or Armenian,
/// sends none and the page keeps its default, <c>en-GB</c>. Filipino (<c>fil-PH</c>) is left out on purpose: it has no
/// ISO 639-1 code, which is what the host passes, so no language the host sends can ask for it.
/// </summary>
internal static class CheckoutComLocales
{
    /// <summary>
    /// The locale to send per ISO 639-1 language. A language that Checkout.com offers in more than one variant is left
    /// out (Chinese has three), because picking one would be a guess about the payer.
    /// </summary>
    private static readonly IReadOnlyDictionary<string, string> ByLanguage =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["ar"] = "ar",
            ["da"] = "da-DK",
            ["de"] = "de-DE",
            ["el"] = "el",
            ["en"] = "en-GB",
            ["es"] = "es-ES",
            ["fi"] = "fi-FI",
            ["fr"] = "fr-FR",
            ["hi"] = "hi-IN",
            ["id"] = "id-ID",
            ["it"] = "it-IT",
            ["ja"] = "ja-JP",
            ["ms"] = "ms-MY",
            ["nb"] = "nb-NO",
            ["nl"] = "nl-NL",
            ["pt"] = "pt-PT",
            ["sv"] = "sv-SE",
            ["th"] = "th-TH",
            ["vi"] = "vi-VN",
        };

    /// <summary>Finds the locale of a hosted payments page for the language the host asked for.</summary>
    /// <param name="language">The ISO 639-1 language of the payment instruction; may be <see langword="null"/>.</param>
    /// <returns>The locale, or <see langword="null"/> when the page should keep its default.</returns>
    public static string? FromLanguage(string? language)
    {
        return language is not null && ByLanguage.TryGetValue(language.Trim(), out var locale) ? locale : null;
    }
}
