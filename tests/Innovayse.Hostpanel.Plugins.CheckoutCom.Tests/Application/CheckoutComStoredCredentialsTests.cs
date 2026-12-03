using System.Net;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.StoredCredentials;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Tests.Application;

/// <summary>Storing cards for a client and charging them later: what is asked of Checkout.com and what is refused.</summary>
public sealed class CheckoutComStoredCredentialsTests
{
    /// <summary>The idempotency key of the charge attempt the tests make.</summary>
    private const string Key = "attempt-0001";

    /// <summary>The address the payer returns to after storing a card.</summary>
    private const string ReturnUrl = "https://panel.example.org/cards/return";

    /// <summary>Builds the context of the customer lookup of the sample client.</summary>
    /// <param name="email">The e-mail address, or <see langword="null"/> for none.</param>
    /// <returns>The context.</returns>
    private static CredentialCustomerContext Context(string? email = CheckoutComSamples.ClientEmail)
    {
        return new CredentialCustomerContext(CheckoutComSamples.ClientReference, email, "Alex Payer");
    }

    /// <summary>Builds the instruction of a renewal of 25.00.</summary>
    /// <param name="currency">The numeric currency code.</param>
    /// <returns>The instruction.</returns>
    private static StoredChargeInstruction Charge(string currency = "978")
    {
        return new StoredChargeInstruction(
            CheckoutComSamples.CustomerId, CheckoutComSamples.CardId, 2500, currency, "INV-1001", Key, null);
    }

    /// <summary>Serves the customer the sample card is stored for.</summary>
    /// <param name="harness">The harness.</param>
    /// <param name="cardIds">The cards stored for the customer.</param>
    private static void ServeCustomer(GatewayHarness harness, params string[] cardIds)
    {
        harness.Handler.Reply(
            HttpMethod.Get,
            CheckoutComSamples.CustomerPath(),
            HttpStatusCode.OK,
            CheckoutComSamples.Customer(CheckoutComSamples.ClientReference, CheckoutComSamples.CardId, cardIds));
    }

    /// <summary>A client with no customer yet gets one made, tied to the client by its metadata.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task EnsureCustomer_NewClient_CreatesTheCustomerWithTheClientReference()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get,
            CheckoutComSamples.CustomerPath(CheckoutComSamples.ClientEmail),
            HttpStatusCode.NotFound,
            CheckoutComSamples.Error("resource_not_found"));
        harness.Handler.Reply(
            HttpMethod.Post,
            CheckoutComSamples.CustomersPath,
            HttpStatusCode.Created,
            $"{{ \"id\": \"{CheckoutComSamples.CustomerId}\" }}");

        var result = await harness.Gateway.EnsureCustomerAsync(Context(), default);

        Assert.Equal(CheckoutComSamples.CustomerId, result.CustomerRef);
        using var body = JsonDocument.Parse(harness.Handler.Requests[1].Body);
        Assert.Equal(CheckoutComSamples.ClientEmail, body.RootElement.GetProperty("email").GetString());
        Assert.Equal(
            CheckoutComSamples.ClientReference,
            body.RootElement.GetProperty("metadata").GetProperty("clientReference").GetString());
    }

    /// <summary>A customer already made for the client is found again and none is made.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task EnsureCustomer_CustomerOfTheSameClient_IsReused()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get,
            CheckoutComSamples.CustomerPath(CheckoutComSamples.ClientEmail),
            HttpStatusCode.OK,
            CheckoutComSamples.Customer(CheckoutComSamples.ClientReference, null));

        var result = await harness.Gateway.EnsureCustomerAsync(Context(), default);

        Assert.Equal(CheckoutComSamples.CustomerId, result.CustomerRef);
        Assert.Single(harness.Handler.Requests);
    }

    /// <summary>A customer found for the address that belongs to another client is refused, so cards are never shared.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task EnsureCustomer_CustomerOfAnotherClient_IsRefused()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get,
            CheckoutComSamples.CustomerPath(CheckoutComSamples.ClientEmail),
            HttpStatusCode.OK,
            CheckoutComSamples.Customer("client-other", null));

        var ex = await Assert.ThrowsAsync<CheckoutComRefusalException>(
            () => harness.Gateway.EnsureCustomerAsync(Context(), default));

        Assert.Equal(CheckoutComRefusalKind.CustomerOfAnotherClient, ex.Kind);
    }

    /// <summary>A client with no usable e-mail address cannot get a customer, and Checkout.com is not asked.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task EnsureCustomer_WithoutAnEmailAddress_IsRefusedBeforeAnyCall()
    {
        var harness = new GatewayHarness();

        var ex = await Assert.ThrowsAsync<CheckoutComRefusalException>(
            () => harness.Gateway.EnsureCustomerAsync(Context(null), default));

        Assert.Equal(CheckoutComRefusalKind.CustomerEmailMissing, ex.Kind);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>The page that stores a card takes no money, is for the customer and stores the card.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task BeginSaveMethod_CreatesAZeroAmountPageForTheCustomer()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Post,
            CheckoutComSamples.HostedPaymentsPath,
            HttpStatusCode.Created,
            CheckoutComSamples.PageCreated());

        var session = await harness.Gateway.BeginSaveMethodAsync(
            new SaveMethodContext(CheckoutComSamples.CustomerId, ReturnUrl), default);

        Assert.Equal(CheckoutComSamples.PageId, session.SessionId);
        Assert.Equal(SaveMethodMode.Redirect, session.Mode);
        Assert.Equal(CheckoutComSamples.RedirectUrl, session.RedirectUrl);
        using var body = JsonDocument.Parse(Assert.Single(harness.Handler.Requests).Body);
        var root = body.RootElement;
        Assert.Equal(0L, root.GetProperty("amount").GetInt64());
        Assert.Equal(CheckoutComSamples.CustomerId, root.GetProperty("customer").GetProperty("id").GetString());
        Assert.Equal(
            "enabled",
            root.GetProperty("payment_method_configuration").GetProperty("card").GetProperty("store_payment_details").GetString());
        Assert.StartsWith("hp-card-", root.GetProperty("reference").GetString(), StringComparison.Ordinal);
        Assert.False(root.TryGetProperty("capture", out _));
    }

    /// <summary>A return address that is not https is refused before any call.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task BeginSaveMethod_ReturnUrlWithoutHttps_IsRefusedBeforeAnyCall()
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentException>(() => harness.Gateway.BeginSaveMethodAsync(
            new SaveMethodContext(CheckoutComSamples.CustomerId, "http://panel.example.org/return"), default));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>A finished card save answers the card Checkout.com stored, with the default flag.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CompleteSaveMethod_FinishedSession_AnswersTheStoredCard()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get, CheckoutComSamples.PagePath(), HttpStatusCode.OK, CheckoutComSamples.Page("Payment Received"));
        harness.Handler.Reply(
            HttpMethod.Get,
            CheckoutComSamples.PaymentPath(),
            HttpStatusCode.OK,
            CheckoutComSamples.CardPayment("Card Verified", "hp-card-0123"));
        ServeCustomer(harness, CheckoutComSamples.CardId);

        var result = await harness.Gateway.CompleteSaveMethodAsync(CheckoutComSamples.PageId, default);

        Assert.True(result.Saved);
        Assert.Equal(CheckoutComSamples.CardId, result.Method?.MethodRef);
        Assert.Equal("4242", result.Method?.Last4);
        Assert.Equal(2031, result.Method?.ExpiryYear);
        Assert.True(result.Method?.IsDefault);
    }

    /// <summary>A page nobody paid saves nothing and does not throw.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CompleteSaveMethod_AbandonedSession_SavesNothing()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get,
            CheckoutComSamples.PagePath(),
            HttpStatusCode.OK,
            CheckoutComSamples.Page("Payment Pending", null));

        var result = await harness.Gateway.CompleteSaveMethodAsync(CheckoutComSamples.PageId, default);

        Assert.False(result.Saved);
        Assert.Null(result.Method);
    }

    /// <summary>The page of an ordinary purchase never stores a card, whatever session id it is passed under.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CompleteSaveMethod_PageOfAPurchase_SavesNothing()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get, CheckoutComSamples.PagePath(), HttpStatusCode.OK, CheckoutComSamples.Page("Payment Received"));
        harness.Handler.Reply(
            HttpMethod.Get,
            CheckoutComSamples.PaymentPath(),
            HttpStatusCode.OK,
            CheckoutComSamples.CardPayment("Captured", "INV-1001"));

        var result = await harness.Gateway.CompleteSaveMethodAsync(CheckoutComSamples.PageId, default);

        Assert.False(result.Saved);
    }

    /// <summary>A captured charge is a success with the payment, the amount and the currency, sent as a renewal.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Charge_CapturedPayment_SucceedsAndSendsAMerchantInitiatedPayment()
    {
        var harness = new GatewayHarness();
        ServeCustomer(harness, CheckoutComSamples.CardId);
        harness.Handler.Reply(
            HttpMethod.Post, CheckoutComSamples.PaymentsPath, HttpStatusCode.Created, CheckoutComSamples.Charge("Authorized"));
        harness.Handler.Reply(
            HttpMethod.Get,
            CheckoutComSamples.PaymentPath(),
            HttpStatusCode.OK,
            CheckoutComSamples.CardPayment("Captured", Key));

        var result = await harness.Gateway.ChargeAsync(Charge(), default);

        Assert.Equal(StoredChargeOutcome.Succeeded, result.Outcome);
        Assert.Equal(CheckoutComSamples.PaymentId, result.TransactionId);
        Assert.Equal(2500L, result.AmountMinor);
        Assert.Equal("978", result.Currency);
        var post = harness.Handler.Requests.Single(r => r.Method == HttpMethod.Post);
        Assert.Equal(Key, post.Headers["Cko-Idempotency-Key"]);
        using var body = JsonDocument.Parse(post.Body);
        var root = body.RootElement;
        Assert.Equal("id", root.GetProperty("source").GetProperty("type").GetString());
        Assert.Equal(CheckoutComSamples.CardId, root.GetProperty("source").GetProperty("id").GetString());
        Assert.Equal(CheckoutComSamples.CustomerId, root.GetProperty("customer").GetProperty("id").GetString());
        Assert.True(root.GetProperty("merchant_initiated").GetBoolean());
        Assert.Equal("Unscheduled", root.GetProperty("payment_type").GetString());
        Assert.Equal(Key, root.GetProperty("reference").GetString());
        Assert.Equal(2500L, root.GetProperty("amount").GetInt64());
    }

    /// <summary>A charge Checkout.com declined is final.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Charge_DeclinedPayment_IsDeclined()
    {
        var harness = new GatewayHarness();
        ServeCustomer(harness, CheckoutComSamples.CardId);
        harness.Handler.Reply(
            HttpMethod.Post,
            CheckoutComSamples.PaymentsPath,
            HttpStatusCode.Created,
            CheckoutComSamples.Charge("Declined", approved: false));
        harness.Handler.Reply(
            HttpMethod.Get,
            CheckoutComSamples.PaymentPath(),
            HttpStatusCode.OK,
            CheckoutComSamples.CardPayment("Declined", Key));

        var result = await harness.Gateway.ChargeAsync(Charge(), default);

        Assert.Equal(StoredChargeOutcome.Declined, result.Outcome);
        Assert.Null(result.TransactionId);
    }

    /// <summary>An authorized payment that is not captured yet is pending, never a success.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Charge_AuthorizedOnly_IsPending()
    {
        var harness = new GatewayHarness();
        ServeCustomer(harness, CheckoutComSamples.CardId);
        harness.Handler.Reply(
            HttpMethod.Post, CheckoutComSamples.PaymentsPath, HttpStatusCode.Created, CheckoutComSamples.Charge("Authorized"));
        harness.Handler.Reply(
            HttpMethod.Get,
            CheckoutComSamples.PaymentPath(),
            HttpStatusCode.OK,
            CheckoutComSamples.CardPayment("Authorized", Key));

        var result = await harness.Gateway.ChargeAsync(Charge(), default);

        Assert.Equal(StoredChargeOutcome.Pending, result.Outcome);
        Assert.Null(result.TransactionId);
    }

    /// <summary>A charge that needs the payer to authenticate answers the address to send the payer to.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Charge_PendingWithARedirect_RequiresAction()
    {
        var harness = new GatewayHarness();
        ServeCustomer(harness, CheckoutComSamples.CardId);
        harness.Handler.Reply(
            HttpMethod.Post,
            CheckoutComSamples.PaymentsPath,
            HttpStatusCode.Accepted,
            CheckoutComSamples.Charge("Pending", redirect: CheckoutComSamples.RedirectUrl));

        var result = await harness.Gateway.ChargeAsync(Charge(), default);

        Assert.Equal(StoredChargeOutcome.ActionRequired, result.Outcome);
        Assert.Equal(CheckoutComSamples.RedirectUrl, result.ActionUrl);
    }

    /// <summary>A card that is not one of the customer's is never charged, and the charge is not sent.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Charge_CardOfAnotherCustomer_IsRefusedBeforeTheCharge()
    {
        var harness = new GatewayHarness();
        ServeCustomer(harness, "src_someone_else");

        var ex = await Assert.ThrowsAsync<CheckoutComRefusalException>(() => harness.Gateway.ChargeAsync(Charge(), default));

        Assert.Equal(CheckoutComRefusalKind.CardNotOfCustomer, ex.Kind);
        Assert.DoesNotContain(harness.Handler.Requests, r => r.Method == HttpMethod.Post);
    }

    /// <summary>A currency the plugin does not charge in is refused before any call.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Charge_OtherCurrency_IsRefusedBeforeAnyCall()
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentException>(() => harness.Gateway.ChargeAsync(Charge("840"), default));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>A key that never charged is not found.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task FindCharge_UnknownKey_IsNotFound()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, CheckoutComSamples.PaymentsPath, HttpStatusCode.OK, "{ \"data\": [] }");

        var lookup = await harness.Gateway.FindChargeAsync(CheckoutComSamples.CustomerId, Key, default);

        Assert.False(lookup.Found);
        Assert.Contains(Key, Assert.Single(harness.Handler.Requests).Query, StringComparison.Ordinal);
    }

    /// <summary>A key that charged is found with how the charge stands.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task FindCharge_PaidCharge_IsFoundAsSucceeded()
    {
        var harness = new GatewayHarness();
        var payment = CheckoutComSamples.CardPayment("Captured", Key);
        harness.Handler.Reply(HttpMethod.Get, CheckoutComSamples.PaymentsPath, HttpStatusCode.OK, $"{{ \"data\": [{payment}] }}");
        harness.Handler.Reply(HttpMethod.Get, CheckoutComSamples.PaymentPath(), HttpStatusCode.OK, payment);

        var lookup = await harness.Gateway.FindChargeAsync(CheckoutComSamples.CustomerId, Key, default);

        Assert.True(lookup.Found);
        Assert.Equal(StoredChargeOutcome.Succeeded, lookup.Outcome);
        Assert.Equal(CheckoutComSamples.PaymentId, lookup.TransactionId);
    }

    /// <summary>The cards of a customer are listed with the default one flagged.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task ListMethods_FlagsTheDefaultCard()
    {
        var harness = new GatewayHarness();
        ServeCustomer(harness, CheckoutComSamples.CardId, "src_other");

        var methods = await harness.Gateway.ListMethodsAsync(CheckoutComSamples.CustomerId, default);

        Assert.Equal(2, methods.Count);
        Assert.True(methods[0].IsDefault);
        Assert.False(methods[1].IsDefault);
        Assert.Equal("Visa", methods[0].Brand);
    }

    /// <summary>A card of the customer is made the default with one change of the customer.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task SetDefaultMethod_CardOfTheCustomer_PatchesTheCustomer()
    {
        var harness = new GatewayHarness();
        ServeCustomer(harness, CheckoutComSamples.CardId);
        harness.Handler.Reply(HttpMethod.Patch, CheckoutComSamples.CustomerPath(), HttpStatusCode.OK, "{}");

        await harness.Gateway.SetDefaultMethodAsync(CheckoutComSamples.CustomerId, CheckoutComSamples.CardId, default);

        var patch = harness.Handler.Requests.Single(r => r.Method == HttpMethod.Patch);
        using var body = JsonDocument.Parse(patch.Body);
        Assert.Equal(CheckoutComSamples.CardId, body.RootElement.GetProperty("default").GetString());
    }

    /// <summary>A card of the customer is removed at Checkout.com.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RemoveMethod_CardOfTheCustomer_DeletesTheInstrument()
    {
        var harness = new GatewayHarness();
        ServeCustomer(harness, CheckoutComSamples.CardId);
        harness.Handler.Reply(HttpMethod.Delete, CheckoutComSamples.InstrumentPath(), HttpStatusCode.NoContent, string.Empty);

        await harness.Gateway.RemoveMethodAsync(CheckoutComSamples.CustomerId, CheckoutComSamples.CardId, default);

        Assert.Contains(harness.Handler.Requests, r => r.Method == HttpMethod.Delete);
    }

    /// <summary>A card that is not the customer's is never removed.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RemoveMethod_CardOfAnotherCustomer_IsRefusedWithoutADelete()
    {
        var harness = new GatewayHarness();
        ServeCustomer(harness, "src_someone_else");

        var ex = await Assert.ThrowsAsync<CheckoutComRefusalException>(
            () => harness.Gateway.RemoveMethodAsync(CheckoutComSamples.CustomerId, CheckoutComSamples.CardId, default));

        Assert.Equal(CheckoutComRefusalKind.CardNotOfCustomer, ex.Kind);
        Assert.DoesNotContain(harness.Handler.Requests, r => r.Method == HttpMethod.Delete);
    }
}
