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

    /// <summary>A valid code comes back trimmed and in capitals.</summary>
    /// <param name="code">The code the host gave.</param>
    /// <param name="expected">The code that is sent.</param>
    [Theory]
    [InlineData("am", "AM")]
    [InlineData(" Gb ", "GB")]
    public void Normalize_ValidCode_IsTrimmedAndCapitalised(string code, string expected)
    {
        Assert.Equal(expected, CheckoutComCountries.Normalize(code));
    }

    /// <summary>A missing or malformed code is left out, never repaired.</summary>
    /// <param name="code">The text.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("GBR")]
    [InlineData("G1")]
    public void Normalize_MissingOrMalformed_IsNull(string? code)
    {
        Assert.Null(CheckoutComCountries.Normalize(code));
    }
}
