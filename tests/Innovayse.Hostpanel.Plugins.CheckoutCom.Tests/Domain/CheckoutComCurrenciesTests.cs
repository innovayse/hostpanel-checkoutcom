using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Tests.Domain;

/// <summary>The currencies the plugin charges in and their numeric codes.</summary>
public sealed class CheckoutComCurrenciesTests
{
    /// <summary>A code is found in any case and carries the numeric code the host uses.</summary>
    /// <param name="alpha">The code as written.</param>
    /// <param name="numeric">The ISO 4217 numeric code.</param>
    [Theory]
    [InlineData("EUR", "978")]
    [InlineData("eur", "978")]
    [InlineData("USD", "840")]
    [InlineData("GBP", "826")]
    [InlineData("JPY", "392")]
    [InlineData("AUD", "036")]
    public void FromAlpha_KnownCode_ReturnsItsNumericCode(string alpha, string numeric)
    {
        var currency = CheckoutComCurrencies.FromAlpha(alpha);

        Assert.NotNull(currency);
        Assert.Equal(numeric, currency.Numeric);
        Assert.Equal(alpha.ToUpperInvariant(), currency.Alpha);
    }

    /// <summary>A currency with three decimals, an unknown code and nothing are not charged in.</summary>
    /// <param name="alpha">The code.</param>
    [Theory]
    [InlineData("KWD")]
    [InlineData("BHD")]
    [InlineData("XXX")]
    [InlineData("")]
    [InlineData(null)]
    public void FromAlpha_UnknownCode_ReturnsNothing(string? alpha)
    {
        Assert.Null(CheckoutComCurrencies.FromAlpha(alpha));
    }
}
