using System.Net;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Tests.Infrastructure;

/// <summary>The HTTP client on its own: how it authorises a call, how it reads an answer, and what a failure reveals.</summary>
public sealed class CheckoutComApiClientTests
{
    /// <summary>A key that must never appear in an exception message or a log line.</summary>
    private const string Key = "sk_sbox_ClientTestKeyValue789";

    /// <summary>The API host the client under test is built for.</summary>
    private static readonly Uri Base = new("https://api.sandbox.checkout.com");

    /// <summary>Builds a client over a handler.</summary>
    /// <param name="handler">The handler standing in for Checkout.com.</param>
    /// <param name="logger">The logger the client writes to.</param>
    /// <returns>The client.</returns>
    private static CheckoutComApiClient ClientOver(HttpMessageHandler handler, CapturingLogger<CheckoutComApiClientTests> logger)
    {
        return new CheckoutComApiClient(new HttpClient(handler), Base, Key, logger);
    }

    /// <summary>A read is sent to the host of the mode with the key as a Bearer token and no idempotency key.</summary>
    [Fact]
    public async Task GetPayment_IsAuthorisedWithTheSecretKeyAsABearerToken()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, CheckoutComSamples.PaymentPath(), HttpStatusCode.OK, CheckoutComSamples.Payment("Captured"));

        var payment = await ClientOver(handler, new()).GetPaymentAsync(CheckoutComSamples.PaymentId, CancellationToken.None);

        var request = Assert.Single(handler.Requests);
        Assert.Equal("api.sandbox.checkout.com", request.Host);
        Assert.Equal("Bearer " + Key, request.Headers["Authorization"]);
        Assert.Contains("application/json", request.Headers["Accept"], StringComparison.Ordinal);
        Assert.False(request.Headers.ContainsKey("Cko-Idempotency-Key"));
        Assert.Equal(CheckoutComSamples.PaymentId, payment.Id);
    }

    /// <summary>The amount, the currency and the total refunded are read from the payment.</summary>
    [Fact]
    public async Task GetPayment_ReadsAmountCurrencyAndTotalRefunded()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, CheckoutComSamples.PaymentPath(), HttpStatusCode.OK, CheckoutComSamples.Payment("Captured", "2500", "EUR", "700"));

        var payment = await ClientOver(handler, new()).GetPaymentAsync(CheckoutComSamples.PaymentId, CancellationToken.None);

        Assert.Equal("Captured", payment.Status);
        Assert.Equal(2500L, payment.AmountMinor);
        Assert.Equal("EUR", payment.CurrencyCode);
        Assert.Equal(700L, payment.RefundedMinor);
    }

    /// <summary>A refund is sent with the idempotency key header and the same text as its reference.</summary>
    [Fact]
    public async Task CreateRefund_SendsTheIdempotencyKeyAndTheReference()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Post, CheckoutComSamples.RefundsPath(), HttpStatusCode.Accepted, CheckoutComSamples.Refund());

        var refund = await ClientOver(handler, new()).CreateRefundAsync(CheckoutComSamples.PaymentId, 500, "hp-key-1", CancellationToken.None);

        var request = Assert.Single(handler.Requests);
        Assert.Equal("hp-key-1", request.Headers["Cko-Idempotency-Key"]);
        Assert.Contains("\"amount\":500", request.Body, StringComparison.Ordinal);
        Assert.Contains("\"reference\":\"hp-key-1\"", request.Body, StringComparison.Ordinal);
        Assert.Equal("act_synthetic_refund", refund.ActionId);
    }

    /// <summary>The actions list is read as a list, with the reference and the approval of each action.</summary>
    [Fact]
    public async Task ListActions_ReadsEveryAction()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Get,
            CheckoutComSamples.ActionsPath(),
            HttpStatusCode.OK,
            CheckoutComSamples.Actions(CheckoutComSamples.Action("act_1", "Refund", "hp-a"), CheckoutComSamples.Action("act_2", "Capture", null, false)));

        var actions = await ClientOver(handler, new()).ListActionsAsync(CheckoutComSamples.PaymentId, CancellationToken.None);

        Assert.Equal(2, actions.Count);
        Assert.Equal(new CheckoutComAction("act_1", "Refund", "hp-a", true), actions[0]);
        Assert.Equal(new CheckoutComAction("act_2", "Capture", null, false), actions[1]);
    }

    /// <summary>An id that holds path characters cannot change the path of the call.</summary>
    [Fact]
    public async Task GetPayment_EscapesTheIdInThePath()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, "/payments/a%2Fb%3Fc", HttpStatusCode.OK, CheckoutComSamples.Payment("Captured"));

        await ClientOver(handler, new()).GetPaymentAsync("a/b?c", CancellationToken.None);

        Assert.Equal("/payments/a%2Fb%3Fc", Assert.Single(handler.Requests).Path);
    }

    /// <summary>A refusal reports the operation, the status and the error type, and nothing of the body, the key or the request.</summary>
    [Fact]
    public async Task Failure_ReportsOnlyTheOperationTheStatusAndTheErrorType()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Post, CheckoutComSamples.RefundsPath(), HttpStatusCode.UnprocessableEntity, CheckoutComSamples.Error("refund_amount_exceeds_balance"));
        var logger = new CapturingLogger<CheckoutComApiClientTests>();

        var ex = await Assert.ThrowsAsync<CheckoutComApiException>(
            () => ClientOver(handler, logger).CreateRefundAsync(CheckoutComSamples.PaymentId, 500, "hp-key-1", CancellationToken.None));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, ex.Status);
        Assert.Equal("refund_amount_exceeds_balance", ex.ErrorType);
        Assert.Equal("Checkout.com create refund failed: HTTP 422 refund_amount_exceeds_balance.", ex.Message);
        Assert.DoesNotContain("leaky_detail_marker", ex.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("req_synthetic", ex.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(Key, ex.ToString(), StringComparison.Ordinal);
        Assert.All(logger.Entries, entry => Assert.DoesNotContain(Key, entry.Message, StringComparison.Ordinal));
        Assert.All(logger.Entries, entry => Assert.DoesNotContain("leaky_detail_marker", entry.Message, StringComparison.Ordinal));
    }

    /// <summary>An error page that is not JSON still reports the status.</summary>
    [Fact]
    public async Task Failure_WithAnHtmlBody_ReportsTheStatusAlone()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, CheckoutComSamples.PaymentPath(), HttpStatusCode.BadGateway, "<html>secret page</html>");

        var ex = await Assert.ThrowsAsync<CheckoutComApiException>(
            () => ClientOver(handler, new()).GetPaymentAsync(CheckoutComSamples.PaymentId, CancellationToken.None));

        Assert.Equal(HttpStatusCode.BadGateway, ex.Status);
        Assert.Null(ex.ErrorType);
        Assert.Equal("Checkout.com get payment failed: HTTP 502.", ex.Message);
    }

    /// <summary>A success answer that is not the JSON the call promises is a failure with no status.</summary>
    /// <param name="body">The body.</param>
    [Theory]
    [InlineData("not json")]
    [InlineData("")]
    [InlineData("null")]
    public async Task Read_AnUnreadableSuccessBody_IsAFailureWithNoStatus(string body)
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, CheckoutComSamples.PaymentPath(), HttpStatusCode.OK, body);

        var ex = await Assert.ThrowsAsync<CheckoutComApiException>(
            () => ClientOver(handler, new()).GetPaymentAsync(CheckoutComSamples.PaymentId, CancellationToken.None));

        Assert.Null(ex.Status);
    }

    /// <summary>A broken connection is a failure with no status that does not repeat what the transport said.</summary>
    [Fact]
    public async Task Transport_ABrokenConnection_IsAFailureWithNoStatus()
    {
        var logger = new CapturingLogger<CheckoutComApiClientTests>();

        var ex = await Assert.ThrowsAsync<CheckoutComApiException>(
            () => ClientOver(new ThrowingHttpMessageHandler(), logger).GetPaymentAsync(CheckoutComSamples.PaymentId, CancellationToken.None));

        Assert.Null(ex.Status);
        Assert.DoesNotContain("connection_marker_secret", ex.Message, StringComparison.Ordinal);
        Assert.All(logger.Entries, entry => Assert.DoesNotContain("connection_marker_secret", entry.Message, StringComparison.Ordinal));
    }

    /// <summary>A cancellation the caller asked for stays a cancellation and is not turned into a failure of Checkout.com.</summary>
    [Fact]
    public async Task Cancellation_ByTheCaller_IsNotWrapped()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, CheckoutComSamples.PaymentPath(), HttpStatusCode.OK, CheckoutComSamples.Payment("Captured"));
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => ClientOver(handler, new()).GetPaymentAsync(CheckoutComSamples.PaymentId, cts.Token));
    }

    /// <summary>A blank key cannot build a client.</summary>
    [Fact]
    public void Constructor_BlankKey_IsRefused()
    {
        Assert.Throws<ArgumentException>(() => new CheckoutComApiClient(new HttpClient(), Base, " ", new CapturingLogger<CheckoutComApiClientTests>()));
    }
}
