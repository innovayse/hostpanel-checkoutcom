using System.Net;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Tests.Application;

/// <summary>The settings: the mode, the two secret keys that never mix, the currency and the optional account settings.</summary>
public sealed class CheckoutComConfigurationTests
{
    /// <summary>A public key, which is no secret key and fits neither mode.</summary>
    private const string PublicKey = "pk_sbox_SyntheticPublicKey";

    /// <summary>Builds a harness with some settings replaced.</summary>
    /// <param name="key">The setting to replace.</param>
    /// <param name="value">Its new value; <see langword="null"/> removes it.</param>
    /// <returns>The harness.</returns>
    private static GatewayHarness With(string key, string? value)
    {
        return new GatewayHarness(new Dictionary<string, string?> { [key] = value });
    }

    /// <summary>Asks for a status, which needs a client and so every setting a call needs.</summary>
    /// <param name="harness">The harness.</param>
    /// <returns>A task that completes with the answer.</returns>
    private static Task<GatewayPaymentStatus> StatusAsync(GatewayHarness harness)
    {
        return harness.Gateway.GetStatusAsync(CheckoutComSamples.PageId, CancellationToken.None);
    }

    /// <summary>An empty mode means the sandbox, so a half-configured plugin moves no real money.</summary>
    /// <param name="mode">An empty or missing mode.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public async Task Mode_Empty_MeansTheSandbox(string? mode)
    {
        var harness = With(CheckoutComConfigKeys.Mode, mode);
        harness.Handler.Reply(HttpMethod.Get, CheckoutComSamples.PagePath(), HttpStatusCode.OK, CheckoutComSamples.Page("Payment Pending", null));

        await StatusAsync(harness);

        var request = Assert.Single(harness.Handler.Requests);
        Assert.Equal(GatewayHarness.SandboxHost, request.Host);
        Assert.Equal("Bearer " + GatewayHarness.SandboxKey, request.Headers["Authorization"]);
    }

    /// <summary>The mode is read in any case and with spaces around it.</summary>
    [Fact]
    public async Task Mode_IsReadWithoutRegardToCaseOrSpaces()
    {
        var harness = With(CheckoutComConfigKeys.Mode, "  Production ");
        harness.Handler.Reply(HttpMethod.Get, CheckoutComSamples.PagePath(), HttpStatusCode.OK, CheckoutComSamples.Page("Payment Pending", null));

        await StatusAsync(harness);

        Assert.Equal(GatewayHarness.ProductionHost, Assert.Single(harness.Handler.Requests).Host);
    }

    /// <summary>A mode that is neither sandbox nor production is refused before any call, so a typo cannot reach real money.</summary>
    /// <param name="mode">The mode.</param>
    [Theory]
    [InlineData("live")]
    [InlineData("test")]
    [InlineData("prod")]
    public async Task Mode_Unknown_IsRefusedBeforeAnyCall(string mode)
    {
        var harness = With(CheckoutComConfigKeys.Mode, mode);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => StatusAsync(harness));

        Assert.Contains("'mode'", ex.Message, StringComparison.Ordinal);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>A production key in sandbox mode is refused before any call, and the message does not repeat the key.</summary>
    [Fact]
    public async Task SandboxMode_WithAProductionKey_IsRefusedBeforeAnyCall()
    {
        var harness = With(CheckoutComConfigKeys.SandboxSecretKey, GatewayHarness.ProductionKey);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => StatusAsync(harness));

        Assert.Contains(CheckoutComConfigKeys.SandboxSecretKey, ex.Message, StringComparison.Ordinal);
        Assert.Contains("sk_sbox_", ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(GatewayHarness.ProductionKey, ex.Message, StringComparison.Ordinal);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>A sandbox key in production mode is refused before any call, and the message does not repeat the key.</summary>
    [Fact]
    public async Task ProductionMode_WithASandboxKey_IsRefusedBeforeAnyCall()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?>
        {
            [CheckoutComConfigKeys.Mode] = "production",
            [CheckoutComConfigKeys.ProductionSecretKey] = GatewayHarness.SandboxKey,
        });

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => StatusAsync(harness));

        Assert.Contains(CheckoutComConfigKeys.ProductionSecretKey, ex.Message, StringComparison.Ordinal);
        Assert.Contains("not 'sk_sbox_'", ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(GatewayHarness.SandboxKey, ex.Message, StringComparison.Ordinal);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>A public key is no secret key and is refused in both modes before any call.</summary>
    /// <param name="mode">The mode.</param>
    /// <param name="setting">The setting that holds the key of the mode.</param>
    [Theory]
    [InlineData("sandbox", CheckoutComConfigKeys.SandboxSecretKey)]
    [InlineData("production", CheckoutComConfigKeys.ProductionSecretKey)]
    public async Task APublicKey_IsRefusedBeforeAnyCall(string mode, string setting)
    {
        var harness = new GatewayHarness(new Dictionary<string, string?>
        {
            [CheckoutComConfigKeys.Mode] = mode,
            [setting] = PublicKey,
        });

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => StatusAsync(harness));

        Assert.DoesNotContain(PublicKey, ex.Message, StringComparison.Ordinal);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>A missing key of the active mode is refused before any call, and it names the setting.</summary>
    /// <param name="mode">The mode.</param>
    /// <param name="setting">The setting that holds the key of the mode.</param>
    [Theory]
    [InlineData("sandbox", CheckoutComConfigKeys.SandboxSecretKey)]
    [InlineData("production", CheckoutComConfigKeys.ProductionSecretKey)]
    public async Task MissingKey_IsRefusedBeforeAnyCall(string mode, string setting)
    {
        var harness = new GatewayHarness(new Dictionary<string, string?>
        {
            [CheckoutComConfigKeys.Mode] = mode,
            [setting] = "  ",
        });

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => StatusAsync(harness));

        Assert.Contains(setting, ex.Message, StringComparison.Ordinal);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>The key is trimmed before it is used, since a pasted key often carries spaces.</summary>
    [Fact]
    public async Task Key_IsTrimmedBeforeUse()
    {
        var harness = With(CheckoutComConfigKeys.SandboxSecretKey, "  " + GatewayHarness.SandboxKey + "\n");
        harness.Handler.Reply(HttpMethod.Get, CheckoutComSamples.PagePath(), HttpStatusCode.OK, CheckoutComSamples.Page("Payment Pending", null));

        await StatusAsync(harness);

        Assert.Equal("Bearer " + GatewayHarness.SandboxKey, Assert.Single(harness.Handler.Requests).Headers["Authorization"]);
    }

    /// <summary>The currency defaults to euros, and the numeric code the host compares is the one of the saved currency.</summary>
    /// <param name="setting">The saved currency, empty for none.</param>
    /// <param name="numeric">The numeric code the host sees.</param>
    [Theory]
    [InlineData(null, "978")]
    [InlineData("", "978")]
    [InlineData("EUR", "978")]
    [InlineData("gbp", "826")]
    [InlineData(" USD ", "840")]
    public void CurrencyCode_FollowsTheSetting(string? setting, string numeric)
    {
        var harness = With(CheckoutComConfigKeys.Currency, setting);

        Assert.Equal(numeric, harness.Gateway.CurrencyCode);
        var plugin = (IPaymentPlugin)harness.Gateway;
        Assert.True(plugin.AcceptsCurrency(numeric));
        Assert.False(plugin.AcceptsCurrency("000"));
    }

    /// <summary>A currency the plugin does not charge in is refused instead of being charged in euros.</summary>
    [Fact]
    public async Task Currency_Unknown_IsRefused()
    {
        var harness = With(CheckoutComConfigKeys.Currency, "KWD");

        Assert.Throws<InvalidOperationException>(() => harness.Gateway.CurrencyCode);
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.CreatePaymentAsync(new PaymentInstruction("INV-1", 100, "https://panel.example.org/r", null, null), CancellationToken.None));
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>An account prefix that could change the host is refused before any call.</summary>
    /// <param name="prefix">The prefix.</param>
    [Theory]
    [InlineData("ABC")]
    [InlineData("a.evil")]
    [InlineData("a/b")]
    [InlineData("a@evil.example")]
    [InlineData("a b")]
    public async Task AccountPrefix_Unsafe_IsRefusedBeforeAnyCall(string prefix)
    {
        var harness = With(CheckoutComConfigKeys.AccountPrefix, prefix);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => StatusAsync(harness));

        Assert.Contains(CheckoutComConfigKeys.AccountPrefix, ex.Message, StringComparison.Ordinal);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>A blank account prefix means none.</summary>
    [Fact]
    public async Task AccountPrefix_Blank_MeansTheSharedHost()
    {
        var harness = With(CheckoutComConfigKeys.AccountPrefix, "  ");
        harness.Handler.Reply(HttpMethod.Get, CheckoutComSamples.PagePath(), HttpStatusCode.OK, CheckoutComSamples.Page("Payment Pending", null));

        await StatusAsync(harness);

        Assert.Equal(GatewayHarness.SandboxHost, Assert.Single(harness.Handler.Requests).Host);
    }

    /// <summary>A billing country that is not two letters is refused before any call.</summary>
    /// <param name="country">The country.</param>
    [Theory]
    [InlineData("GBR")]
    [InlineData("G")]
    [InlineData("1A")]
    public async Task BillingCountry_NotTwoLetters_IsRefusedBeforeAnyCall(string country)
    {
        var harness = With(CheckoutComConfigKeys.BillingCountry, country);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.CreatePaymentAsync(new PaymentInstruction("INV-1", 100, "https://panel.example.org/r", null, null), CancellationToken.None));

        Assert.Contains(CheckoutComConfigKeys.BillingCountry, ex.Message, StringComparison.Ordinal);
        Assert.Empty(harness.Handler.Requests);
    }
}
