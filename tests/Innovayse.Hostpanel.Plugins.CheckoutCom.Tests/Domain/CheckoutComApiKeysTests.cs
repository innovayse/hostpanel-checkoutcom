using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Tests.Domain;

/// <summary>The shape of secret keys: a key belongs to exactly one mode, and nothing else is a key.</summary>
public sealed class CheckoutComApiKeysTests
{
    /// <summary>A sandbox key is accepted in sandbox mode and refused in production mode.</summary>
    [Fact]
    public void Matches_SandboxKey_FitsOnlyTheSandbox()
    {
        const string key = "sk_sbox_abcdef123456";

        Assert.True(CheckoutComApiKeys.Matches(CheckoutComMode.Sandbox, key));
        Assert.False(CheckoutComApiKeys.Matches(CheckoutComMode.Production, key));
    }

    /// <summary>A production key is accepted in production mode and refused in sandbox mode.</summary>
    [Fact]
    public void Matches_ProductionKey_FitsOnlyProduction()
    {
        const string key = "sk_43ed9a7f-0000-1111-2222-abcdefabcdef";

        Assert.True(CheckoutComApiKeys.Matches(CheckoutComMode.Production, key));
        Assert.False(CheckoutComApiKeys.Matches(CheckoutComMode.Sandbox, key));
    }

    /// <summary>A public key, a bare prefix, an empty text and a wrong-case prefix fit neither mode.</summary>
    /// <param name="key">The text that is not a secret key.</param>
    [Theory]
    [InlineData("pk_sbox_abcdef123456")]
    [InlineData("pk_43ed9a7f-0000-1111-2222-abcdefabcdef")]
    [InlineData("sk_sbox_")]
    [InlineData("sk_")]
    [InlineData("")]
    [InlineData("SK_SBOX_abcdef")]
    [InlineData("xsk_sbox_abcdef")]
    public void Matches_NotASecretKey_FitsNeitherMode(string key)
    {
        Assert.False(CheckoutComApiKeys.Matches(CheckoutComMode.Sandbox, key));
        Assert.False(CheckoutComApiKeys.Matches(CheckoutComMode.Production, key));
    }

    /// <summary>The prefixes are the ones the keys start with, and an undefined mode is refused.</summary>
    [Fact]
    public void Prefix_NamesTheStartOfEachKindOfKey()
    {
        Assert.Equal("sk_sbox_", CheckoutComApiKeys.Prefix(CheckoutComMode.Sandbox));
        Assert.Equal("sk_", CheckoutComApiKeys.Prefix(CheckoutComMode.Production));
        Assert.Throws<ArgumentOutOfRangeException>(() => CheckoutComApiKeys.Prefix((CheckoutComMode)0));
    }
}
