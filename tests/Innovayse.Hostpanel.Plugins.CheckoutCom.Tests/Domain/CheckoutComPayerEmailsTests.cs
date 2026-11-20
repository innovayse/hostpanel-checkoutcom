using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Tests.Domain;

/// <summary>The payer's e-mail address that goes to Checkout.com: sent trimmed, or left out, never altered.</summary>
public sealed class CheckoutComPayerEmailsTests
{
    /// <summary>An address with one at sign and text on both sides is passed on, trimmed.</summary>
    [Fact]
    public void Normalize_AnAddress_IsTrimmed()
    {
        Assert.Equal("payer@example.org", CheckoutComPayerEmails.Normalize("  payer@example.org\t"));
    }

    /// <summary>An address that is missing, empty, misplaced or holding white space is left out.</summary>
    /// <param name="email">The address the host gave.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("payer")]
    [InlineData("@example.org")]
    [InlineData("payer@")]
    [InlineData("pa@yer@example.org")]
    [InlineData("pa yer@example.org")]
    [InlineData("payer@exa\nmple.org")]
    public void Normalize_AnAddressThatCannotBeSent_IsLeftOut(string? email)
    {
        Assert.Null(CheckoutComPayerEmails.Normalize(email));
    }

    /// <summary>An address of the longest length is passed on, one a character longer is left out, never cut.</summary>
    [Fact]
    public void Normalize_TheLongestAddress_IsInclusive()
    {
        var longest = new string('a', 242) + "@example.org";
        var tooLong = "a" + longest;

        Assert.Equal(254, longest.Length);
        Assert.Equal(longest, CheckoutComPayerEmails.Normalize(longest));
        Assert.Null(CheckoutComPayerEmails.Normalize(tooLong));
    }
}
