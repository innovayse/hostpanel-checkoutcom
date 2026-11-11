using System.Net;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Tests.Application;

/// <summary>Starting a payment: the request that reaches Checkout.com, and what is handed back to the host.</summary>
public sealed class CheckoutComCreatePaymentTests
{
    /// <summary>The address the payer returns to.</summary>
    private const string ReturnUrl = "https://panel.example.org/invoices/1001/return";

    /// <summary>Builds the instruction of an invoice of 10.50.</summary>
    /// <param name="returnUrl">The return address.</param>
    /// <param name="amountMinor">The amount in minor units.</param>
    /// <param name="description">The description, or <see langword="null"/> for none.</param>
    /// <returns>The instruction.</returns>
    private static PaymentInstruction Instruction(string returnUrl = ReturnUrl, long amountMinor = 1050, string? description = "Hosting, one month")
    {
        return new PaymentInstruction("INV-1001", amountMinor, returnUrl, description, "en");
    }

    /// <summary>Starts a payment against a fake that answers the create call.</summary>
    /// <param name="harness">The harness.</param>
    /// <param name="answer">The JSON body the fake answers.</param>
    /// <param name="instruction">The instruction to send.</param>
    /// <returns>The session.</returns>
    private static async Task<PaymentSession> StartAsync(GatewayHarness harness, string answer, PaymentInstruction? instruction = null)
    {
        harness.Handler.Reply(HttpMethod.Post, CheckoutComSamples.HostedPaymentsPath, HttpStatusCode.Created, answer);
        return await harness.Gateway.CreatePaymentAsync(instruction ?? Instruction(), CancellationToken.None);
    }

    /// <summary>The page id and the Checkout.com address come back, and the request carries the amount as a whole number, the currency and the return address.</summary>
    [Fact]
    public async Task Create_SendsTheHostedPageRequestAndReturnsTheSession()
    {
        var harness = new GatewayHarness();

        var session = await StartAsync(harness, CheckoutComSamples.PageCreated());

        Assert.Equal(CheckoutComSamples.PageId, session.GatewayOrderId);
        Assert.Equal(CheckoutComSamples.RedirectUrl, session.RedirectUrl);
        var request = Assert.Single(harness.Handler.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal(GatewayHarness.SandboxHost, request.Host);
        Assert.Equal("Bearer " + GatewayHarness.SandboxKey, request.Headers["Authorization"]);
        using var body = JsonDocument.Parse(request.Body);
        var root = body.RootElement;
        Assert.Equal(JsonValueKind.Number, root.GetProperty("amount").ValueKind);
        Assert.Equal(1050L, root.GetProperty("amount").GetInt64());
        Assert.Equal("EUR", root.GetProperty("currency").GetString());
        Assert.Equal("INV-1001", root.GetProperty("reference").GetString());
        Assert.Equal("Hosting, one month", root.GetProperty("description").GetString());
        Assert.Equal(ReturnUrl, root.GetProperty("success_url").GetString());
        Assert.Equal(ReturnUrl, root.GetProperty("cancel_url").GetString());
        Assert.Equal(ReturnUrl, root.GetProperty("failure_url").GetString());
        Assert.Equal("INV-1001", root.GetProperty("metadata").GetProperty("orderNumber").GetString());
    }

    /// <summary>A whole-unit currency sends the host's amount as it is: nothing is converted.</summary>
    [Fact]
    public async Task Create_InYen_SendsTheAmountUnchanged()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [CheckoutComConfigKeys.Currency] = "JPY" });

        await StartAsync(harness, CheckoutComSamples.PageCreated(), Instruction(amountMinor: 1050));

        using var body = JsonDocument.Parse(Assert.Single(harness.Handler.Requests).Body);
        Assert.Equal(1050L, body.RootElement.GetProperty("amount").GetInt64());
        Assert.Equal("JPY", body.RootElement.GetProperty("currency").GetString());
    }

    /// <summary>The largest amount a long holds is sent exactly, without overflow or rounding.</summary>
    [Fact]
    public async Task Create_WithTheLargestAmount_SendsItExactly()
    {
        var harness = new GatewayHarness();

        await StartAsync(harness, CheckoutComSamples.PageCreated(), Instruction(amountMinor: long.MaxValue));

        using var body = JsonDocument.Parse(Assert.Single(harness.Handler.Requests).Body);
        Assert.Equal(long.MaxValue, body.RootElement.GetProperty("amount").GetInt64());
    }

    /// <summary>Without a description the order number is the description.</summary>
    /// <param name="description">A missing or blank description.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public async Task Create_WithoutADescription_UsesTheOrderNumber(string? description)
    {
        var harness = new GatewayHarness();

        await StartAsync(harness, CheckoutComSamples.PageCreated(), Instruction(description: description));

        using var body = JsonDocument.Parse(Assert.Single(harness.Handler.Requests).Body);
        Assert.Equal("INV-1001", body.RootElement.GetProperty("description").GetString());
    }

    /// <summary>By default no processing channel and no billing address are sent.</summary>
    [Fact]
    public async Task Create_ByDefault_SendsNoProcessingChannelAndNoBilling()
    {
        var harness = new GatewayHarness();

        await StartAsync(harness, CheckoutComSamples.PageCreated());

        using var body = JsonDocument.Parse(Assert.Single(harness.Handler.Requests).Body);
        Assert.False(body.RootElement.TryGetProperty("processing_channel_id", out _));
        Assert.False(body.RootElement.TryGetProperty("billing", out _));
    }

    /// <summary>A saved processing channel and billing country go into the request, the country in capitals.</summary>
    [Fact]
    public async Task Create_WithChannelAndCountry_SendsThem()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?>
        {
            [CheckoutComConfigKeys.ProcessingChannelId] = " pc_synthetic ",
            [CheckoutComConfigKeys.BillingCountry] = "gb",
        });

        await StartAsync(harness, CheckoutComSamples.PageCreated());

        using var body = JsonDocument.Parse(Assert.Single(harness.Handler.Requests).Body);
        Assert.Equal("pc_synthetic", body.RootElement.GetProperty("processing_channel_id").GetString());
        Assert.Equal("GB", body.RootElement.GetProperty("billing").GetProperty("address").GetProperty("country").GetString());
    }

    /// <summary>An account prefix goes in front of the host of the mode the call is made in.</summary>
    /// <param name="mode">The mode setting.</param>
    /// <param name="expectedHost">The host the call must reach.</param>
    [Theory]
    [InlineData("sandbox", "abc123.api.sandbox.checkout.com")]
    [InlineData("production", "abc123.api.checkout.com")]
    public async Task Create_WithAnAccountPrefix_CallsTheHostOfThatAccount(string mode, string expectedHost)
    {
        var harness = new GatewayHarness(new Dictionary<string, string?>
        {
            [CheckoutComConfigKeys.Mode] = mode,
            [CheckoutComConfigKeys.AccountPrefix] = "abc123",
        });

        await StartAsync(harness, CheckoutComSamples.PageCreated(redirect: "https://pay.checkout.com/page/hpp_synthetic_1"));

        Assert.Equal(expectedHost, Assert.Single(harness.Handler.Requests).Host);
    }

    /// <summary>In production mode the production key and the production host are used.</summary>
    [Fact]
    public async Task Create_InProductionMode_UsesTheProductionKeyAndHost()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [CheckoutComConfigKeys.Mode] = "production" });

        await StartAsync(harness, CheckoutComSamples.PageCreated(redirect: "https://pay.checkout.com/page/hpp_synthetic_1"));

        var request = Assert.Single(harness.Handler.Requests);
        Assert.Equal(GatewayHarness.ProductionHost, request.Host);
        Assert.Equal("Bearer " + GatewayHarness.ProductionKey, request.Headers["Authorization"]);
    }

    /// <summary>A return address that is not an absolute https address is refused before any call.</summary>
    /// <param name="returnUrl">The address.</param>
    [Theory]
    [InlineData("http://panel.example.org/return")]
    [InlineData("/relative/return")]
    [InlineData("ftp://panel.example.org/return")]
    [InlineData("")]
    public async Task Create_ReturnUrlThatIsNotHttps_IsRefusedBeforeAnyCall(string returnUrl)
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentException>(
            () => harness.Gateway.CreatePaymentAsync(Instruction(returnUrl), CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>An amount that is zero or negative is refused before any call.</summary>
    /// <param name="amountMinor">The amount.</param>
    [Theory]
    [InlineData(0L)]
    [InlineData(-1L)]
    [InlineData(long.MinValue)]
    public async Task Create_AmountNotAboveZero_IsRefusedBeforeAnyCall(long amountMinor)
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => harness.Gateway.CreatePaymentAsync(Instruction(amountMinor: amountMinor), CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>A redirect address that is not Checkout.com's is never handed to the host.</summary>
    /// <param name="redirect">The address Checkout.com named.</param>
    [Theory]
    [InlineData("https://evil.example/page")]
    [InlineData("https://checkout.com.evil.example/page")]
    [InlineData("http://pay.checkout.com/page")]
    [InlineData("pay.checkout.com/page")]
    public async Task Create_RedirectToAForeignAddress_IsRefused(string redirect)
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<CheckoutComApiException>(() => StartAsync(harness, CheckoutComSamples.PageCreated(redirect: redirect)));
    }

    /// <summary>An answer with no page id, no redirect or no links is refused: the host would have nothing to track or to open.</summary>
    [Fact]
    public async Task Create_AnswerWithoutAnIdOrARedirect_IsRefused()
    {
        var withoutId = new GatewayHarness();
        var withoutRedirect = new GatewayHarness();

        await Assert.ThrowsAsync<CheckoutComApiException>(() => StartAsync(withoutId, CheckoutComSamples.PageCreated(id: null)));
        await Assert.ThrowsAsync<CheckoutComApiException>(() => StartAsync(withoutRedirect, CheckoutComSamples.PageCreated(redirect: null)));
    }

    /// <summary>A refusal by Checkout.com is raised with its status, so the host sees the payment was not started.</summary>
    [Fact]
    public async Task Create_RefusedByCheckoutCom_IsRaisedWithTheStatus()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Post, CheckoutComSamples.HostedPaymentsPath, HttpStatusCode.UnprocessableEntity, CheckoutComSamples.Error());

        var ex = await Assert.ThrowsAsync<CheckoutComApiException>(() => harness.Gateway.CreatePaymentAsync(Instruction(), CancellationToken.None));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, ex.Status);
    }

    /// <summary>A missing instruction is refused.</summary>
    [Fact]
    public async Task Create_NullInstruction_IsRefused()
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentNullException>(() => harness.Gateway.CreatePaymentAsync(null!, CancellationToken.None));
    }
}
