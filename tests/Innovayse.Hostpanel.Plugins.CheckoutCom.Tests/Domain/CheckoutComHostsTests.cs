using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Tests.Domain;

/// <summary>
/// The API hosts, the account prefix and the check that a payer is only sent to a Checkout.com address.
/// </summary>
public sealed class CheckoutComHostsTests
{
    /// <summary>Without a prefix each mode has its own shared host.</summary>
    [Fact]
    public void ApiBaseAddress_WithoutAPrefix_IsTheSharedHostOfTheMode()
    {
        var sandbox = CheckoutComHosts.ApiBaseAddress(CheckoutComMode.Sandbox, null);
        var production = CheckoutComHosts.ApiBaseAddress(CheckoutComMode.Production, null);

        Assert.Equal("https://api.sandbox.checkout.com/", sandbox.ToString());
        Assert.Equal("https://api.checkout.com/", production.ToString());
    }

    /// <summary>With a prefix the prefix goes in front of the host of the mode.</summary>
    [Fact]
    public void ApiBaseAddress_WithAPrefix_PutsItInFrontOfTheHost()
    {
        var sandbox = CheckoutComHosts.ApiBaseAddress(CheckoutComMode.Sandbox, "abc123");
        var production = CheckoutComHosts.ApiBaseAddress(CheckoutComMode.Production, "abc123");

        Assert.Equal("https://abc123.api.sandbox.checkout.com/", sandbox.ToString());
        Assert.Equal("https://abc123.api.checkout.com/", production.ToString());
    }

    /// <summary>A prefix that could change the host it is joined to is refused, and so is an undefined mode.</summary>
    /// <param name="prefix">The unsafe prefix.</param>
    [Theory]
    [InlineData("")]
    [InlineData("ABC")]
    [InlineData("a.b")]
    [InlineData("a/b")]
    [InlineData("a@evil")]
    [InlineData("a-b")]
    [InlineData("a b")]
    [InlineData("abcdefghijklmnopqrstuvwxyz0123456")]
    public void ApiBaseAddress_UnsafePrefix_IsRefused(string prefix)
    {
        Assert.Throws<ArgumentException>(() => CheckoutComHosts.ApiBaseAddress(CheckoutComMode.Sandbox, prefix));
        Assert.False(CheckoutComHosts.IsValidAccountPrefix(prefix));
    }

    /// <summary>An undefined mode has no host.</summary>
    [Fact]
    public void ApiBaseAddress_UndefinedMode_IsRefused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => CheckoutComHosts.ApiBaseAddress((CheckoutComMode)0, null));
    }

    /// <summary>The longest prefix and a prefix of letters and digits are accepted.</summary>
    [Fact]
    public void IsValidAccountPrefix_LowerCaseLettersAndDigits_IsAccepted()
    {
        Assert.True(CheckoutComHosts.IsValidAccountPrefix("a1"));
        Assert.True(CheckoutComHosts.IsValidAccountPrefix(new string('a', 32)));
    }

    /// <summary>An https address on checkout.com or a subdomain is a Checkout.com address.</summary>
    /// <param name="url">The address.</param>
    [Theory]
    [InlineData("https://pay.checkout.com/page/hpp_1")]
    [InlineData("https://pay.sandbox.checkout.com/page/hpp_1")]
    [InlineData("https://CHECKOUT.COM/x")]
    public void IsCheckoutHttpsUrl_CheckoutComAddress_IsAccepted(string url)
    {
        Assert.True(CheckoutComHosts.IsCheckoutHttpsUrl(url));
    }

    /// <summary>A foreign host, a lookalike, a clear-text scheme, a relative address and nothing are refused.</summary>
    /// <param name="url">The address.</param>
    [Theory]
    [InlineData("https://evil.example/page")]
    [InlineData("https://checkout.com.evil.example/page")]
    [InlineData("https://notcheckout.com/page")]
    [InlineData("https://evil.example/?u=https://pay.checkout.com")]
    [InlineData("https://pay.checkout.com@evil.example/page")]
    [InlineData("http://pay.checkout.com/page")]
    [InlineData("/page/hpp_1")]
    [InlineData("")]
    [InlineData(null)]
    public void IsCheckoutHttpsUrl_AnythingElse_IsRefused(string? url)
    {
        Assert.False(CheckoutComHosts.IsCheckoutHttpsUrl(url));
    }
}
