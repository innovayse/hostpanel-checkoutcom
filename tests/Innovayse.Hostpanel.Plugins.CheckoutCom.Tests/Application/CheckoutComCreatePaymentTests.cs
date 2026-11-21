using System.Net;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Configuration;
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
    private static PaymentInstruction Instruction(
        string returnUrl = ReturnUrl,
        long amountMinor = 1050,
        string? description = "Hosting, one month")
    {
        return new PaymentInstruction("INV-1001", amountMinor, returnUrl, description, "en");
    }

    /// <summary>Starts a payment against a fake that answers the create call.</summary>
    /// <param name="harness">The harness.</param>
    /// <param name="answer">The JSON body the fake answers.</param>
    /// <param name="instruction">The instruction to send.</param>
    /// <returns>The session.</returns>
    private static async Task<PaymentSession> StartAsync(
        GatewayHarness harness,
        string answer,
        PaymentInstruction? instruction = null)
    {
        harness.Handler.Reply(HttpMethod.Post, CheckoutComSamples.HostedPaymentsPath, HttpStatusCode.Created, answer);
        return await harness.Gateway.CreatePaymentAsync(instruction ?? Instruction(), default);
    }

    /// <summary>Reads the JSON body of the one request the fake received.</summary>
    /// <param name="harness">The harness.</param>
    /// <returns>The parsed body; the caller disposes it.</returns>
    private static JsonDocument SentBody(GatewayHarness harness)
    {
        return JsonDocument.Parse(Assert.Single(harness.Handler.Requests).Body);
    }

    /// <summary>
    /// The page id and the Checkout.com address come back, and the request carries what the page needs.
    /// </summary>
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
        using var body = SentBody(harness);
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

    /// <summary>A client the host knows no country for gets the country of the settings, in capitals.</summary>
    [Fact]
    public async Task Create_WithoutAClientCountry_SendsTheSettingsCountry()
    {
        var harness = new GatewayHarness(
            new Dictionary<string, string?> { [CheckoutComConfigKeys.BillingCountry] = "gb" });

        await StartAsync(harness, CheckoutComSamples.PageCreated());

        using var body = SentBody(harness);
        var country = body.RootElement.GetProperty("billing").GetProperty("address").GetProperty("country");
        Assert.Equal("GB", country.GetString());
    }

    /// <summary>The country of the client the host gives wins over the one of the settings, in capitals.</summary>
    [Fact]
    public async Task Create_WithAClientCountry_SendsTheClientCountry()
    {
        var harness = new GatewayHarness(
            new Dictionary<string, string?> { [CheckoutComConfigKeys.BillingCountry] = "gb" });

        await StartAsync(
            harness,
            CheckoutComSamples.PageCreated(),
            Instruction() with { BillingCountry = "am" });

        using var body = SentBody(harness);
        var country = body.RootElement.GetProperty("billing").GetProperty("address").GetProperty("country");
        Assert.Equal("AM", country.GetString());
    }

    /// <summary>A client country that is not a two letter code is not sent: the country of the settings is.</summary>
    /// <param name="clientCountry">The country the host gave.</param>
    [Theory]
    [InlineData("")]
    [InlineData("ARM")]
    [InlineData("A1")]
    public async Task Create_WithAnInvalidClientCountry_SendsTheSettingsCountry(string clientCountry)
    {
        var harness = new GatewayHarness(
            new Dictionary<string, string?> { [CheckoutComConfigKeys.BillingCountry] = "gb" });

        await StartAsync(
            harness,
            CheckoutComSamples.PageCreated(),
            Instruction() with { BillingCountry = clientCountry });

        using var body = SentBody(harness);
        var country = body.RootElement.GetProperty("billing").GetProperty("address").GetProperty("country");
        Assert.Equal("GB", country.GetString());
    }

    /// <summary>A whole-unit currency sends the host's amount as it is: nothing is converted.</summary>
    [Fact]
    public async Task Create_InYen_SendsTheAmountUnchanged()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [CheckoutComConfigKeys.Currency] = "JPY" });

        await StartAsync(harness, CheckoutComSamples.PageCreated(), Instruction(amountMinor: 1050));

        using var body = SentBody(harness);
        Assert.Equal(1050L, body.RootElement.GetProperty("amount").GetInt64());
        Assert.Equal("JPY", body.RootElement.GetProperty("currency").GetString());
    }

    /// <summary>The largest amount a long holds is sent exactly, without overflow or rounding.</summary>
    [Fact]
    public async Task Create_WithTheLargestAmount_SendsItExactly()
    {
        var harness = new GatewayHarness();

        await StartAsync(harness, CheckoutComSamples.PageCreated(), Instruction(amountMinor: long.MaxValue));

        using var body = SentBody(harness);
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

        using var body = SentBody(harness);
        Assert.Equal("INV-1001", body.RootElement.GetProperty("description").GetString());
    }

    /// <summary>The language of the instruction becomes the locale of the page when Checkout.com has it.</summary>
    /// <param name="language">The language of the instruction.</param>
    /// <param name="locale">The locale that must be sent.</param>
    [Theory]
    [InlineData("en", "en-GB")]
    [InlineData("de", "de-DE")]
    [InlineData("DE", "de-DE")]
    [InlineData("ar", "ar")]
    public async Task Create_WithALanguageCheckoutComHas_SendsItsLocale(string language, string locale)
    {
        var harness = new GatewayHarness();
        var instruction = new PaymentInstruction("INV-1001", 1050, ReturnUrl, null, language);

        await StartAsync(harness, CheckoutComSamples.PageCreated(), instruction);

        using var body = SentBody(harness);
        Assert.Equal(locale, body.RootElement.GetProperty("locale").GetString());
    }

    /// <summary>A language Checkout.com has no page in, or none, sends no locale and keeps the default page.</summary>
    /// <param name="language">The language of the instruction.</param>
    [Theory]
    [InlineData("ru")]
    [InlineData("hy")]
    [InlineData("zh")]
    [InlineData("")]
    [InlineData(null)]
    public async Task Create_WithALanguageCheckoutComLacks_SendsNoLocale(string? language)
    {
        var harness = new GatewayHarness();
        var instruction = new PaymentInstruction("INV-1001", 1050, ReturnUrl, null, language);

        await StartAsync(harness, CheckoutComSamples.PageCreated(), instruction);

        using var body = SentBody(harness);
        Assert.False(body.RootElement.TryGetProperty("locale", out _));
    }

    /// <summary>By default no processing channel is sent.</summary>
    [Fact]
    public async Task Create_ByDefault_SendsNoProcessingChannel()
    {
        var harness = new GatewayHarness();

        await StartAsync(harness, CheckoutComSamples.PageCreated());

        using var body = SentBody(harness);
        Assert.False(body.RootElement.TryGetProperty("processing_channel_id", out _));
    }

    /// <summary>A saved processing channel goes into the request.</summary>
    [Fact]
    public async Task Create_WithAChannel_SendsIt()
    {
        var channel = new Dictionary<string, string?>
        {
            [CheckoutComConfigKeys.ProcessingChannelId] = " pc_synthetic ",
        };
        var harness = new GatewayHarness(channel);

        await StartAsync(harness, CheckoutComSamples.PageCreated());

        using var body = SentBody(harness);
        Assert.Equal("pc_synthetic", body.RootElement.GetProperty("processing_channel_id").GetString());
    }

    /// <summary>
    /// The account prefix saved for the mode goes in front of the host of that mode, and only that one.
    /// </summary>
    /// <param name="mode">The mode setting.</param>
    /// <param name="expectedHost">The host the call must reach.</param>
    [Theory]
    [InlineData("sandbox", "sbxprefix.api.sandbox.checkout.com")]
    [InlineData("production", "prodprefx.api.checkout.com")]
    public async Task Create_WithAnAccountPrefix_CallsTheHostOfThatAccount(string mode, string expectedHost)
    {
        var harness = new GatewayHarness(new Dictionary<string, string?>
        {
            [CheckoutComConfigKeys.Mode] = mode,
            [CheckoutComConfigKeys.SandboxAccountPrefix] = "sbxprefix",
            [CheckoutComConfigKeys.ProductionAccountPrefix] = "prodprefx",
        });

        await StartAsync(harness, CheckoutComSamples.PageCreated(redirect: "https://pay.checkout.com/page/hpp_1"));

        Assert.Equal(expectedHost, Assert.Single(harness.Handler.Requests).Host);
    }

    /// <summary>In production mode the production key and the production host are used.</summary>
    [Fact]
    public async Task Create_InProductionMode_UsesTheProductionKeyAndHost()
    {
        var harness = new GatewayHarness(
            new Dictionary<string, string?> { [CheckoutComConfigKeys.Mode] = "production" });

        await StartAsync(harness, CheckoutComSamples.PageCreated(redirect: "https://pay.checkout.com/page/hpp_1"));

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
            () => harness.Gateway.CreatePaymentAsync(Instruction(returnUrl), default));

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
            () => harness.Gateway.CreatePaymentAsync(Instruction(amountMinor: amountMinor), default));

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

        var ex = await Assert.ThrowsAsync<CheckoutComRefusalException>(
            () => StartAsync(harness, CheckoutComSamples.PageCreated(redirect: redirect)));

        Assert.Equal(CheckoutComRefusalKind.ForeignRedirect, ex.Kind);
    }

    /// <summary>
    /// An answer with no page id, no redirect or no links is refused: the host would have nothing to open.
    /// </summary>
    [Fact]
    public async Task Create_AnswerWithoutAnIdOrARedirect_IsRefused()
    {
        var withoutId = new GatewayHarness();
        var withoutRedirect = new GatewayHarness();

        var first = await Assert.ThrowsAsync<CheckoutComRefusalException>(
            () => StartAsync(withoutId, CheckoutComSamples.PageCreated(id: null)));
        var second = await Assert.ThrowsAsync<CheckoutComRefusalException>(
            () => StartAsync(withoutRedirect, CheckoutComSamples.PageCreated(redirect: null)));

        Assert.Equal(CheckoutComRefusalKind.MissingPage, first.Kind);
        Assert.Equal(CheckoutComRefusalKind.MissingPage, second.Kind);
    }

    /// <summary>
    /// A refusal by Checkout.com is raised with its status, so the host sees the payment was not started.
    /// </summary>
    [Fact]
    public async Task Create_RefusedByCheckoutCom_IsRaisedWithTheStatus()
    {
        var harness = new GatewayHarness();
        var path = CheckoutComSamples.HostedPaymentsPath;
        harness.Handler.Reply(HttpMethod.Post, path, HttpStatusCode.UnprocessableEntity, CheckoutComSamples.Error());

        var ex = await Assert.ThrowsAsync<CheckoutComApiException>(
            () => harness.Gateway.CreatePaymentAsync(Instruction(), default));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, ex.Status);
    }

    /// <summary>A missing instruction is refused.</summary>
    [Fact]
    public async Task Create_NullInstruction_IsRefused()
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentNullException>(() => harness.Gateway.CreatePaymentAsync(null!, default));
    }

    /// <summary>The payment is captured as soon as it is authorized, whatever the account default is.</summary>
    [Fact]
    public async Task Create_AlwaysAsksForCapture()
    {
        var harness = new GatewayHarness();

        await StartAsync(harness, CheckoutComSamples.PageCreated());

        using var body = SentBody(harness);
        Assert.True(body.RootElement.GetProperty("capture").GetBoolean());
    }

    /// <summary>The e-mail address of the payer, when the host knows it, goes to Checkout.com as the customer.</summary>
    [Fact]
    public async Task Create_WithThePayerEmail_SendsItAsTheCustomer()
    {
        var harness = new GatewayHarness();
        var instruction = new PaymentInstruction(
            "INV-1001", 1050, ReturnUrl, "Hosting", "en", false, null, " payer@example.org ");

        await StartAsync(harness, CheckoutComSamples.PageCreated(), instruction);

        using var body = SentBody(harness);
        Assert.Equal("payer@example.org", body.RootElement.GetProperty("customer").GetProperty("email").GetString());
    }

    /// <summary>An address that is missing or cannot be sent as it is leaves the customer out of the request.</summary>
    /// <param name="email">The address the host gave.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("no-at-sign")]
    [InlineData("two@@example.org")]
    [InlineData("white space@example.org")]
    public async Task Create_WithoutAUsableEmail_LeavesTheCustomerOut(string? email)
    {
        var harness = new GatewayHarness();
        var instruction = new PaymentInstruction("INV-1001", 1050, ReturnUrl, "Hosting", "en", false, null, email);

        await StartAsync(harness, CheckoutComSamples.PageCreated(), instruction);

        using var body = SentBody(harness);
        Assert.False(body.RootElement.TryGetProperty("customer", out _));
    }

    /// <summary>The payment method lists of the settings are sent as arrays of ids.</summary>
    [Fact]
    public async Task Create_WithPaymentMethodLists_SendsThem()
    {
        var harness = new GatewayHarness(
            new Dictionary<string, string?>
            {
                [CheckoutComConfigKeys.AllowedPaymentMethods] = "card, applepay,card",
                [CheckoutComConfigKeys.DisabledPaymentMethods] = "paypal",
            });

        await StartAsync(harness, CheckoutComSamples.PageCreated());

        using var body = SentBody(harness);
        var allowed = body.RootElement.GetProperty("allow_payment_methods").EnumerateArray();
        Assert.Equal(new[] { "card", "applepay" }, allowed.Select(m => m.GetString()).ToArray());
        var disabled = body.RootElement.GetProperty("disabled_payment_methods").EnumerateArray();
        Assert.Equal(new[] { "paypal" }, disabled.Select(m => m.GetString()).ToArray());
    }

    /// <summary>Without lists the request names no payment method, so the account's own methods apply.</summary>
    [Fact]
    public async Task Create_WithoutPaymentMethodLists_SendsNoneOfThem()
    {
        var harness = new GatewayHarness();

        await StartAsync(harness, CheckoutComSamples.PageCreated());

        using var body = SentBody(harness);
        Assert.False(body.RootElement.TryGetProperty("allow_payment_methods", out _));
        Assert.False(body.RootElement.TryGetProperty("disabled_payment_methods", out _));
    }

    /// <summary>A list that holds something that is not an id is refused before any call, naming the setting.</summary>
    /// <param name="key">The setting that holds the list.</param>
    [Theory]
    [InlineData("allowed_payment_methods")]
    [InlineData("disabled_payment_methods")]
    public async Task Create_WithABadPaymentMethodList_IsRefusedBeforeAnyCall(string key)
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [key] = "card, Not An Id" });

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.CreatePaymentAsync(Instruction(), default));

        Assert.Contains(key, ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("Not An Id", ex.Message, StringComparison.Ordinal);
        Assert.Empty(harness.Handler.Requests);
    }
}
