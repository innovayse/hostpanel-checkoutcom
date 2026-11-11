using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Tests.Domain;

/// <summary>The shape check of the billing country code.</summary>
public sealed class CheckoutComCountriesTests
{
    /// <summary>Two ASCII letters, in either case, are a country code.</summary>
    /// <param name="code">The code.</param>
    [Theory]
    [InlineData("GB")]
    [InlineData("am")]
    public void IsAlpha2_TwoLetters_IsAccepted(string code)
    {
        Assert.True(CheckoutComCountries.IsAlpha2(code));
    }

    /// <summary>A different length, a digit, a non-ASCII letter and a space are not.</summary>
    /// <param name="code">The text.</param>
    [Theory]
    [InlineData("")]
    [InlineData("G")]
    [InlineData("GBR")]
    [InlineData("G1")]
    [InlineData("ÉA")]
    [InlineData("G ")]
    public void IsAlpha2_AnythingElse_IsRefused(string code)
    {
        Assert.False(CheckoutComCountries.IsAlpha2(code));
    }
}
