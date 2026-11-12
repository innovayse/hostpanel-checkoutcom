using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Tests.Domain;

/// <summary>The locale of a hosted payments page for the language the host asks for.</summary>
public sealed class CheckoutComLocalesTests
{
    /// <summary>A language Checkout.com has a page in becomes the locale it names, whatever the case.</summary>
    /// <param name="language">The ISO 639-1 language.</param>
    /// <param name="expected">The locale Checkout.com accepts.</param>
    [Theory]
    [InlineData("ar", "ar")]
    [InlineData("de", "de-DE")]
    [InlineData("DE", "de-DE")]
    [InlineData(" fr ", "fr-FR")]
    [InlineData("en", "en-GB")]
    [InlineData("ja", "ja-JP")]
    [InlineData("nb", "nb-NO")]
    public void FromLanguage_ALanguageCheckoutComHas_ReadsItsLocale(string language, string expected)
    {
        Assert.Equal(expected, CheckoutComLocales.FromLanguage(language));
    }

    /// <summary>
    /// A language with no page, one with several variants to choose from, or none at all answers no locale, so the page
    /// keeps its default.
    /// </summary>
    /// <param name="language">The language.</param>
    [Theory]
    [InlineData("ru")]
    [InlineData("hy")]
    [InlineData("zh")]
    [InlineData("de-DE")]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData(null)]
    public void FromLanguage_AnyOtherLanguage_AnswersNoLocale(string? language)
    {
        Assert.Null(CheckoutComLocales.FromLanguage(language));
    }
}
