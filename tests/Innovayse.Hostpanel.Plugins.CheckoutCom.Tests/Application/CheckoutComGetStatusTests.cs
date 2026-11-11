using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Tests.Support;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Tests.Application;

/// <summary>Reading the state of a payment: what counts as paid, what is final, and what is only unclear.</summary>
public sealed class CheckoutComGetStatusTests
{
    /// <summary>Serves a page and the payment made on it, then reads the status.</summary>
    /// <param name="harness">The harness.</param>
    /// <param name="pageStatus">The page status word.</param>
    /// <param name="payment">The payment answer, or <see langword="null"/> when no payment is served.</param>
    /// <param name="paymentId">The payment id the page names; <see langword="null"/> leaves it out.</param>
    /// <returns>The status.</returns>
    private static async Task<GatewayPaymentStatus> ReadAsync(
        GatewayHarness harness, string pageStatus, string? payment = null, string? paymentId = CheckoutComSamples.PaymentId)
    {
        harness.Handler.Reply(HttpMethod.Get, CheckoutComSamples.PagePath(), HttpStatusCode.OK, CheckoutComSamples.Page(pageStatus, paymentId));
        if (payment is not null)
        {
            harness.Handler.Reply(HttpMethod.Get, CheckoutComSamples.PaymentPath(), HttpStatusCode.OK, payment);
        }

        return await harness.Gateway.GetStatusAsync(CheckoutComSamples.PageId, CancellationToken.None);
    }

    /// <summary>Asserts that a status is pending, credits nothing, and that a warning was written.</summary>
    /// <param name="harness">The harness whose logger is read.</param>
    /// <param name="status">The status.</param>
    private static void AssertPendingWithAWarning(GatewayHarness harness, GatewayPaymentStatus status)
    {
        Assert.Equal(GatewayPaymentState.Pending, status.State);
        Assert.Null(status.TransactionId);
        Assert.Null(status.AmountMinor);
        Assert.Null(status.Currency);
        Assert.Contains(harness.Logger.Entries, entry => entry.Level == LogLevel.Warning);
    }

    /// <summary>A captured payment is paid, with the payment id, the amount and the numeric currency the host compares with the invoice.</summary>
    [Fact]
    public async Task GetStatus_CapturedPayment_IsPaidWithAmountAndCurrency()
    {
        var harness = new GatewayHarness();

        var status = await ReadAsync(harness, "Payment Received", CheckoutComSamples.Payment("Captured", "2500", "EUR"));

        Assert.Equal(GatewayPaymentState.Paid, status.State);
        Assert.Equal(CheckoutComSamples.PaymentId, status.TransactionId);
        Assert.Equal(2500L, status.AmountMinor);
        Assert.Equal("978", status.Currency);
        Assert.Equal("Captured", status.RawStatus);
        Assert.DoesNotContain(harness.Logger.Entries, entry => entry.Level == LogLevel.Warning);
    }

    /// <summary>The page is read first and the payment it names second, each once, with the key of the mode.</summary>
    [Fact]
    public async Task GetStatus_ReadsThePageThenThePayment()
    {
        var harness = new GatewayHarness();

        await ReadAsync(harness, "Payment Received", CheckoutComSamples.Payment("Captured"));

        Assert.Equal(new[] { CheckoutComSamples.PagePath(), CheckoutComSamples.PaymentPath() }, harness.Handler.Requests.Select(r => r.Path).ToArray());
        Assert.All(harness.Handler.Requests, request => Assert.Equal("Bearer " + GatewayHarness.SandboxKey, request.Headers["Authorization"]));
    }

    /// <summary>A payment that was captured and refunded since is still one that was paid.</summary>
    /// <param name="status">The payment status word.</param>
    [Theory]
    [InlineData("Paid")]
    [InlineData("Partially Refunded")]
    [InlineData("Refunded")]
    [InlineData("captured")]
    public async Task GetStatus_OtherStatusesThatTookTheMoney_ArePaid(string status)
    {
        var harness = new GatewayHarness();

        var result = await ReadAsync(harness, "Payment Received", CheckoutComSamples.Payment(status));

        Assert.Equal(GatewayPaymentState.Paid, result.State);
    }

    /// <summary>A payment that ended without money is declined.</summary>
    /// <param name="status">The payment status word.</param>
    [Theory]
    [InlineData("Declined")]
    [InlineData("Canceled")]
    [InlineData("Expired")]
    [InlineData("Voided")]
    public async Task GetStatus_FinalFailureOfThePayment_IsDeclined(string status)
    {
        var harness = new GatewayHarness();

        var result = await ReadAsync(harness, "Payment Received", CheckoutComSamples.Payment(status));

        Assert.Equal(GatewayPaymentState.Declined, result.State);
        Assert.Null(result.TransactionId);
        Assert.Equal(status, result.RawStatus);
    }

    /// <summary>A payment that is not finished, or a status the plugin does not know, is pending.</summary>
    /// <param name="status">The payment status word.</param>
    [Theory]
    [InlineData("Pending")]
    [InlineData("Authorized")]
    [InlineData("Card Verified")]
    [InlineData("Partially Captured")]
    [InlineData("Chargeback")]
    [InlineData("A Brand New Status")]
    public async Task GetStatus_UnfinishedOrUnknownPayment_IsPending(string status)
    {
        var harness = new GatewayHarness();

        var result = await ReadAsync(harness, "Payment Received", CheckoutComSamples.Payment(status));

        Assert.Equal(GatewayPaymentState.Pending, result.State);
        Assert.Null(result.TransactionId);
    }

    /// <summary>A page nobody has paid yet is pending and no payment is looked up.</summary>
    /// <param name="pageStatus">The page status word.</param>
    [Theory]
    [InlineData("Payment Pending")]
    [InlineData("A Brand New Page Status")]
    public async Task GetStatus_PageWithoutAPayment_IsPendingAndNoPaymentIsRead(string pageStatus)
    {
        var harness = new GatewayHarness();

        var result = await ReadAsync(harness, pageStatus, paymentId: null);

        Assert.Equal(GatewayPaymentState.Pending, result.State);
        Assert.Single(harness.Handler.Requests);
    }

    /// <summary>A page that expired unpaid is declined.</summary>
    [Fact]
    public async Task GetStatus_ExpiredPage_IsDeclined()
    {
        var harness = new GatewayHarness();

        var result = await ReadAsync(harness, "Expired", paymentId: null);

        Assert.Equal(GatewayPaymentState.Declined, result.State);
        Assert.Single(harness.Handler.Requests);
    }

    /// <summary>A paid payment whose amount does not read as a whole positive number is pending with a warning, never paid.</summary>
    /// <param name="amountJson">The raw JSON amount, <see langword="null"/> for a missing one.</param>
    [Theory]
    [InlineData("10.5")]
    [InlineData("2500.0")]
    [InlineData("\"2500\"")]
    [InlineData("1e3")]
    [InlineData("0")]
    [InlineData("-2500")]
    [InlineData("9223372036854775808")]
    [InlineData("null")]
    [InlineData(null)]
    public async Task GetStatus_PaidWithAnAmountThatDoesNotCheckOut_IsPendingWithAWarning(string? amountJson)
    {
        var harness = new GatewayHarness();

        var status = await ReadAsync(harness, "Payment Received", CheckoutComSamples.Payment("Captured", amountJson));

        AssertPendingWithAWarning(harness, status);
    }

    /// <summary>A paid payment in a currency the plugin does not know, or in none, is pending with a warning.</summary>
    /// <param name="currency">The currency, <see langword="null"/> for a missing one.</param>
    [Theory]
    [InlineData("XXX")]
    [InlineData("KWD")]
    [InlineData("")]
    [InlineData(null)]
    public async Task GetStatus_PaidInAnUnknownCurrency_IsPendingWithAWarning(string? currency)
    {
        var harness = new GatewayHarness();

        var status = await ReadAsync(harness, "Payment Received", CheckoutComSamples.Payment("Captured", "2500", currency));

        AssertPendingWithAWarning(harness, status);
    }

    /// <summary>A paid answer for another payment than the page names is pending with a warning, never paid.</summary>
    [Fact]
    public async Task GetStatus_PaidAnswerForAnotherPayment_IsPendingWithAWarning()
    {
        var harness = new GatewayHarness();

        var status = await ReadAsync(harness, "Payment Received", CheckoutComSamples.Payment("Captured", id: "pay_someone_else"));

        AssertPendingWithAWarning(harness, status);
    }

    /// <summary>A declined answer for another payment is not read as the decline of this one.</summary>
    [Fact]
    public async Task GetStatus_DeclinedAnswerForAnotherPayment_IsPendingWithAWarning()
    {
        var harness = new GatewayHarness();

        var status = await ReadAsync(harness, "Payment Received", CheckoutComSamples.Payment("Declined", id: "pay_someone_else"));

        AssertPendingWithAWarning(harness, status);
    }

    /// <summary>An answer for another page is pending with a warning, even when it says the page expired or was paid.</summary>
    /// <param name="pageStatus">The page status word of the other page.</param>
    [Theory]
    [InlineData("Expired")]
    [InlineData("Payment Received")]
    public async Task GetStatus_AnswerForAnotherPage_IsPendingWithAWarning(string pageStatus)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, CheckoutComSamples.PagePath(), HttpStatusCode.OK, CheckoutComSamples.Page(pageStatus, id: "hpp_someone_else"));

        var status = await harness.Gateway.GetStatusAsync(CheckoutComSamples.PageId, CancellationToken.None);

        AssertPendingWithAWarning(harness, status);
        Assert.Single(harness.Handler.Requests);
    }

    /// <summary>A page that says a payment was received but names none is pending with a warning.</summary>
    [Fact]
    public async Task GetStatus_ReceivedPageWithoutAPaymentId_IsPendingWithAWarning()
    {
        var harness = new GatewayHarness();

        var status = await ReadAsync(harness, "Payment Received", paymentId: null);

        AssertPendingWithAWarning(harness, status);
        Assert.Single(harness.Handler.Requests);
    }

    /// <summary>A page Checkout.com does not know is declined when no other mode holds it.</summary>
    [Fact]
    public async Task GetStatus_UnknownPage_IsDeclined()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [CheckoutComConfigKeys.ProductionSecretKey] = null });
        harness.Handler.Reply(HttpMethod.Get, CheckoutComSamples.PagePath(), HttpStatusCode.NotFound, CheckoutComSamples.Error("resource_not_found"));

        var status = await harness.Gateway.GetStatusAsync(CheckoutComSamples.PageId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Declined, status.State);
        Assert.Null(status.TransactionId);
        Assert.Single(harness.Handler.Requests);
    }

    /// <summary>A page unknown in this mode but known in the other is a setup mistake that is raised, not a payment that never happened.</summary>
    [Fact]
    public async Task GetStatus_PageThatExistsInTheOtherMode_IsRaisedAsAModeMismatch()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, CheckoutComSamples.PagePath(), HttpStatusCode.NotFound, CheckoutComSamples.Error("resource_not_found"), GatewayHarness.SandboxKey);
        harness.Handler.Reply(HttpMethod.Get, CheckoutComSamples.PagePath(), HttpStatusCode.OK, CheckoutComSamples.Page("Payment Received"), GatewayHarness.ProductionKey);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => harness.Gateway.GetStatusAsync(CheckoutComSamples.PageId, CancellationToken.None));

        Assert.Contains("production mode", ex.Message, StringComparison.Ordinal);
        Assert.Contains("sandbox mode", ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(GatewayHarness.ProductionKey, ex.Message, StringComparison.Ordinal);
        Assert.Equal(GatewayHarness.ProductionHost, harness.Handler.Requests[1].Host);
    }

    /// <summary>A page unknown in both modes is declined.</summary>
    [Fact]
    public async Task GetStatus_PageUnknownInBothModes_IsDeclined()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, CheckoutComSamples.PagePath(), HttpStatusCode.NotFound, CheckoutComSamples.Error());

        var status = await harness.Gateway.GetStatusAsync(CheckoutComSamples.PageId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Declined, status.State);
        Assert.Equal(2, harness.Handler.Requests.Count);
    }

    /// <summary>When the look under the other mode's key is itself refused, the question is unanswered and it is raised, never read as a decline.</summary>
    [Fact]
    public async Task GetStatus_OtherModeLookRefused_IsRaisedNotDeclined()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, CheckoutComSamples.PagePath(), HttpStatusCode.NotFound, CheckoutComSamples.Error(), GatewayHarness.SandboxKey);
        harness.Handler.Reply(HttpMethod.Get, CheckoutComSamples.PagePath(), HttpStatusCode.Unauthorized, CheckoutComSamples.Error("unauthorized"), GatewayHarness.ProductionKey);

        var ex = await Assert.ThrowsAsync<CheckoutComApiException>(() => harness.Gateway.GetStatusAsync(CheckoutComSamples.PageId, CancellationToken.None));

        Assert.Equal(HttpStatusCode.Unauthorized, ex.Status);
    }

    /// <summary>Every refusal that is not a missing page, and an outage, is raised: none of them says anything about the payment.</summary>
    /// <param name="status">The HTTP status.</param>
    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.UnprocessableEntity)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task GetStatus_AnyOtherFailureOfThePageRead_IsRaised(HttpStatusCode status)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, CheckoutComSamples.PagePath(), status, CheckoutComSamples.Error());

        var ex = await Assert.ThrowsAsync<CheckoutComApiException>(() => harness.Gateway.GetStatusAsync(CheckoutComSamples.PageId, CancellationToken.None));

        Assert.Equal(status, ex.Status);
    }

    /// <summary>A payment Checkout.com does not know although the page names it is unclear, so it is raised and not read as a decline.</summary>
    [Fact]
    public async Task GetStatus_NamedPaymentNotFound_IsRaisedNotDeclined()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, CheckoutComSamples.PagePath(), HttpStatusCode.OK, CheckoutComSamples.Page("Payment Received"));
        harness.Handler.Reply(HttpMethod.Get, CheckoutComSamples.PaymentPath(), HttpStatusCode.NotFound, CheckoutComSamples.Error());

        var ex = await Assert.ThrowsAsync<CheckoutComApiException>(() => harness.Gateway.GetStatusAsync(CheckoutComSamples.PageId, CancellationToken.None));

        Assert.Equal(HttpStatusCode.NotFound, ex.Status);
    }

    /// <summary>A failure of the payment read is raised.</summary>
    [Fact]
    public async Task GetStatus_PaymentReadFails_IsRaised()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, CheckoutComSamples.PagePath(), HttpStatusCode.OK, CheckoutComSamples.Page("Payment Received"));
        harness.Handler.Reply(HttpMethod.Get, CheckoutComSamples.PaymentPath(), HttpStatusCode.ServiceUnavailable, CheckoutComSamples.Error());

        await Assert.ThrowsAsync<CheckoutComApiException>(() => harness.Gateway.GetStatusAsync(CheckoutComSamples.PageId, CancellationToken.None));
    }

    /// <summary>An empty or missing order id is refused before any call.</summary>
    /// <param name="id">The id.</param>
    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public async Task GetStatus_BlankOrderId_IsRefusedBeforeAnyCall(string id)
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentException>(() => harness.Gateway.GetStatusAsync(id, CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>Neither a key nor an answer body reaches a log line, whatever the outcome.</summary>
    [Fact]
    public async Task GetStatus_NeverLogsAKeyOrABody()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, CheckoutComSamples.PagePath(), HttpStatusCode.InternalServerError, CheckoutComSamples.Error());

        await Assert.ThrowsAsync<CheckoutComApiException>(() => harness.Gateway.GetStatusAsync(CheckoutComSamples.PageId, CancellationToken.None));

        Assert.All(harness.Logger.Entries, entry =>
        {
            Assert.DoesNotContain(GatewayHarness.SandboxKey, entry.Message, StringComparison.Ordinal);
            Assert.DoesNotContain(GatewayHarness.ProductionKey, entry.Message, StringComparison.Ordinal);
            Assert.DoesNotContain("leaky_detail_marker", entry.Message, StringComparison.Ordinal);
        });
    }
}
