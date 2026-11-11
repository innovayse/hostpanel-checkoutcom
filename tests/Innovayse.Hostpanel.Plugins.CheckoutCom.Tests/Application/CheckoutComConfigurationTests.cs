using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Tests.Application;

/// <summary>
/// The settings: the mode, the two secret keys that never mix, the currency and the account settings. Each is read
/// through the gateway, the way the host reaches it.
/// </summary>
public sealed class CheckoutComConfigurationTests
{
    /// <summary>A public key, which is no secret key and fits neither mode.</summary>
    private const string PublicKey = "pk_sbox_SyntheticPublicKey";

    /// <summary>Builds a harness with one setting replaced.</summary>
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
        return harness.Gateway.GetStatusAsync(CheckoutComSamples.PageId, default);
    }

    /// <summary>Asks to start a payment, which needs the currency and the page settings as well.</summary>
    /// <param name="harness">The harness.</param>
    /// <returns>A task that completes with the session.</returns>
    private static Task<PaymentSession> StartAsync(GatewayHarness harness)
    {
        var instruction = new PaymentInstruction("INV-1", 100, "https://panel.example.org/r", null, null);
        return harness.Gateway.CreatePaymentAsync(instruction, default);
    }

    /// <summary>Serves a pending page, so that a status call succeeds.</summary>
    /// <param name="harness">The harness.</param>
    private static void ServePendingPage(GatewayHarness harness)
    {
        var page = CheckoutComSamples.Page("Payment Pending", null);
        harness.Handler.Reply(HttpMethod.Get, CheckoutComSamples.PagePath(), HttpStatusCode.OK, page);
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
        ServePendingPage(harness);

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
        ServePendingPage(harness);

        await StatusAsync(harness);

        Assert.Equal(GatewayHarness.ProductionHost, Assert.Single(harness.Handler.Requests).Host);
    }

    /// <summary>
    /// A mode that is neither sandbox nor production is refused before any call, so a typo cannot pay live.
    /// </summary>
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

    /// <summary>
    /// A production key in sandbox mode is refused before any call, and the message does not repeat the key.
    /// </summary>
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

    /// <summary>
    /// A sandbox key in production mode is refused before any call, and the message does not repeat the key.
    /// </summary>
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
        ServePendingPage(harness);

        await StatusAsync(harness);

        var request = Assert.Single(harness.Handler.Requests);
        Assert.Equal("Bearer " + GatewayHarness.SandboxKey, request.Headers["Authorization"]);
    }

    /// <summary>
    /// The currency defaults to euros, and the numeric code the host compares is the one of the saved currency.
    /// </summary>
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
        var plugin = (IPaymentPlugin)harness.Gateway;

        Assert.Equal(numeric, harness.Gateway.CurrencyCode);
        Assert.True(plugin.AcceptsCurrency(numeric));
        Assert.False(plugin.AcceptsCurrency("000"));
    }

    /// <summary>
    /// A currency the plugin does not charge in does not make the code getter throw, so the host can still list
    /// gateways: no currency is accepted, not even the placeholder code the getter answers, and a payment is refused
    /// with a message that names the setting.
    /// </summary>
    [Fact]
    public async Task Currency_Unknown_MatchesNoInvoiceAndRefusesThePayment()
    {
        var harness = With(CheckoutComConfigKeys.Currency, "KWD");
        var plugin = (IPaymentPlugin)harness.Gateway;

        Assert.Equal(string.Empty, harness.Gateway.CurrencyCode);
        Assert.False(plugin.AcceptsCurrency("414"));
        Assert.False(plugin.AcceptsCurrency("978"));
        Assert.False(plugin.AcceptsCurrency(harness.Gateway.CurrencyCode));
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => StartAsync(harness));
        Assert.Contains(CheckoutComConfigKeys.Currency, ex.Message, StringComparison.Ordinal);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// An account prefix that could change the host is refused before any call, in the setting of its mode.
    /// </summary>
    /// <param name="mode">The mode.</param>
    /// <param name="setting">The prefix setting of the mode.</param>
    /// <param name="prefix">The prefix.</param>
    [Theory]
    [InlineData("sandbox", CheckoutComConfigKeys.SandboxAccountPrefix, "ABC")]
    [InlineData("sandbox", CheckoutComConfigKeys.SandboxAccountPrefix, "a.evil")]
    [InlineData("production", CheckoutComConfigKeys.ProductionAccountPrefix, "a/b")]
    [InlineData("production", CheckoutComConfigKeys.ProductionAccountPrefix, "a@evil.example")]
    [InlineData("production", CheckoutComConfigKeys.ProductionAccountPrefix, "a b")]
    public async Task AccountPrefix_Unsafe_IsRefusedBeforeAnyCall(string mode, string setting, string prefix)
    {
        var harness = new GatewayHarness(new Dictionary<string, string?>
        {
            [CheckoutComConfigKeys.Mode] = mode,
            [setting] = prefix,
        });

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => StatusAsync(harness));

        Assert.Contains(setting, ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(prefix, ex.Message, StringComparison.Ordinal);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>The prefix of the other mode is not looked at, so a bad one there does not stop this mode.</summary>
    [Fact]
    public async Task AccountPrefix_OfTheOtherMode_IsNotUsed()
    {
        var harness = With(CheckoutComConfigKeys.ProductionAccountPrefix, "NOT VALID");
        ServePendingPage(harness);

        await StatusAsync(harness);

        Assert.Equal(GatewayHarness.SandboxHost, Assert.Single(harness.Handler.Requests).Host);
    }

    /// <summary>
    /// A page unknown in this mode is declined, not raised, when the other mode's account prefix is not valid: that
    /// mode cannot be asked, so no look is possible, and nothing is called for it.
    /// </summary>
    [Fact]
    public async Task AccountPrefix_OfTheOtherModeNotValid_MeansNoLookForAnUnknownPage()
    {
        var harness = With(CheckoutComConfigKeys.ProductionAccountPrefix, "NOT VALID");
        var missing = CheckoutComSamples.Error("resource_not_found");
        harness.Handler.Reply(HttpMethod.Get, CheckoutComSamples.PagePath(), HttpStatusCode.NotFound, missing);

        var status = await StatusAsync(harness);

        Assert.Equal(GatewayPaymentState.Declined, status.State);
        Assert.Equal(GatewayHarness.SandboxHost, Assert.Single(harness.Handler.Requests).Host);
    }

    /// <summary>A blank account prefix means none.</summary>
    [Fact]
    public async Task AccountPrefix_Blank_MeansTheSharedHost()
    {
        var harness = With(CheckoutComConfigKeys.SandboxAccountPrefix, "  ");
        ServePendingPage(harness);

        await StatusAsync(harness);

        Assert.Equal(GatewayHarness.SandboxHost, Assert.Single(harness.Handler.Requests).Host);
    }

    /// <summary>The billing country the page request needs is required: without one no call is made.</summary>
    /// <param name="country">A missing or blank country.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public async Task BillingCountry_Missing_IsRefusedBeforeAnyCall(string? country)
    {
        var harness = With(CheckoutComConfigKeys.BillingCountry, country);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => StartAsync(harness));

        Assert.Contains(CheckoutComConfigKeys.BillingCountry, ex.Message, StringComparison.Ordinal);
        Assert.Contains("required", ex.Message, StringComparison.Ordinal);
        Assert.Empty(harness.Handler.Requests);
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

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => StartAsync(harness));

        Assert.Contains(CheckoutComConfigKeys.BillingCountry, ex.Message, StringComparison.Ordinal);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// A processing channel that is not a <c>pc_</c> id is refused before any call and is not repeated.
    /// </summary>
    /// <param name="channel">The channel.</param>
    [Theory]
    [InlineData("synthetic")]
    [InlineData("pc_UPPER")]
    [InlineData("pc_a\",\"x\":\"y")]
    public async Task ProcessingChannel_NotAnId_IsRefusedBeforeAnyCall(string channel)
    {
        var harness = With(CheckoutComConfigKeys.ProcessingChannelId, channel);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => StartAsync(harness));

        Assert.Contains(CheckoutComConfigKeys.ProcessingChannelId, ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(channel, ex.Message, StringComparison.Ordinal);
        Assert.Empty(harness.Handler.Requests);
    }
}
