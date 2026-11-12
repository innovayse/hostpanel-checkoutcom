using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Exceptions.Enums;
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
        GatewayHarness harness,
        string pageStatus,
        string? payment = null,
        string? paymentId = CheckoutComSamples.PaymentId)
    {
        var page = CheckoutComSamples.Page(pageStatus, paymentId);
        harness.Handler.Reply(HttpMethod.Get, CheckoutComSamples.PagePath(), HttpStatusCode.OK, page);
        if (payment is not null)
        {
            harness.Handler.Reply(HttpMethod.Get, CheckoutComSamples.PaymentPath(), HttpStatusCode.OK, payment);
        }

        return await harness.Gateway.GetStatusAsync(CheckoutComSamples.PageId, default);
    }

    /// <summary>
    /// Asserts that a status is pending and credits nothing, and that exactly one warning was written, which names the
    /// id it is about and holds no key.
    /// </summary>
    /// <param name="harness">The harness whose logger is read.</param>
    /// <param name="status">The status.</param>
    /// <param name="template">A part of the message template the warning must have.</param>
    /// <param name="id">The id the warning must name.</param>
    private static void AssertPendingWithAWarning(
        GatewayHarness harness,
        GatewayPaymentStatus status,
        string template,
        string id)
    {
        Assert.Equal(GatewayPaymentState.Pending, status.State);
        Assert.Null(status.TransactionId);
        Assert.Null(status.AmountMinor);
        Assert.Null(status.Currency);
        var warning = Assert.Single(harness.Logger.Warnings);
        Assert.Contains(template, warning.Template, StringComparison.Ordinal);
        Assert.Contains(id, warning.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(GatewayHarness.SandboxKey, warning.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(GatewayHarness.ProductionKey, warning.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// A captured payment is paid, with the payment id, the amount and the numeric currency for the host.
    /// </summary>
    [Fact]
    public async Task GetStatus_CapturedPayment_IsPaidWithAmountAndCurrency()
    {
        var harness = new GatewayHarness();

        var status = await ReadAsync(
            harness,
            "Payment Received",
            CheckoutComSamples.Payment("Captured", "2500", "EUR"));

        Assert.Equal(GatewayPaymentState.Paid, status.State);
        Assert.Equal(CheckoutComSamples.PaymentId, status.TransactionId);
        Assert.Equal(2500L, status.AmountMinor);
        Assert.Equal("978", status.Currency);
        Assert.Equal("Captured", status.RawStatus);
        Assert.Empty(harness.Logger.Warnings);
    }

    /// <summary>The page is read first and the payment it names second, each once, with the key of the mode.</summary>
    [Fact]
    public async Task GetStatus_ReadsThePageThenThePayment()
    {
        var harness = new GatewayHarness();

        await ReadAsync(harness, "Payment Received", CheckoutComSamples.Payment("Captured"));

        var paths = harness.Handler.Requests.Select(r => r.Path).ToArray();
        Assert.Equal(new[] { CheckoutComSamples.PagePath(), CheckoutComSamples.PaymentPath() }, paths);
        var expectedAuthorization = "Bearer " + GatewayHarness.SandboxKey;
        Assert.All(
            harness.Handler.Requests,
            request => Assert.Equal(expectedAuthorization, request.Headers["Authorization"]));
    }

    /// <summary>A payment that was captured and refunded since is still one that was paid.</summary>
    /// <param name="status">The payment status word.</param>
    [Theory]
    [InlineData("Paid")]
    [InlineData("Partially Refunded")]
    [InlineData("Refunded")]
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
    [InlineData("Voided,Pending")]
    [InlineData("captured")]
    [InlineData("PAID")]
    public async Task GetStatus_UnfinishedOrUnknownPayment_IsPending(string status)
    {
        var harness = new GatewayHarness();

        var result = await ReadAsync(harness, "Payment Received", CheckoutComSamples.Payment(status));

        Assert.Equal(GatewayPaymentState.Pending, result.State);
        Assert.Null(result.TransactionId);
    }

    /// <summary>A status text longer than the host takes is cut before it is passed on.</summary>
    [Fact]
    public async Task GetStatus_LongStatusText_IsCutForTheHost()
    {
        var harness = new GatewayHarness();
        var longStatus = new string('x', 500);

        var result = await ReadAsync(harness, "Payment Received", CheckoutComSamples.Payment(longStatus));

        Assert.Equal(GatewayPaymentState.Pending, result.State);
        Assert.Equal(64, result.RawStatus?.Length);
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

    /// <summary>A paid payment whose amount does not read as a whole positive number is pending, never paid.</summary>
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
        var payment = CheckoutComSamples.Payment("Captured", amountJson);

        var status = await ReadAsync(harness, "Payment Received", payment);

        AssertPendingWithAWarning(
            harness,
            status,
            "currency or amount does not check out",
            CheckoutComSamples.PaymentId);
        Assert.Contains("Captured", Assert.Single(harness.Logger.Warnings).Message, StringComparison.Ordinal);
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
        var payment = CheckoutComSamples.Payment("Captured", "2500", currency);

        var status = await ReadAsync(harness, "Payment Received", payment);

        AssertPendingWithAWarning(
            harness,
            status,
            "currency or amount does not check out",
            CheckoutComSamples.PaymentId);
    }

    /// <summary>A paid answer for another payment than the page names is pending with a warning, never paid.</summary>
    [Fact]
    public async Task GetStatus_PaidAnswerForAnotherPayment_IsPendingWithAWarning()
    {
        var harness = new GatewayHarness();
        var payment = CheckoutComSamples.Payment("Captured", id: "pay_someone_else");

        var status = await ReadAsync(harness, "Payment Received", payment);

        AssertPendingWithAWarning(harness, status, "answer is for another payment", CheckoutComSamples.PaymentId);
    }

    /// <summary>A declined answer for another payment is not read as the decline of this one.</summary>
    [Fact]
    public async Task GetStatus_DeclinedAnswerForAnotherPayment_IsPendingWithAWarning()
    {
        var harness = new GatewayHarness();
        var payment = CheckoutComSamples.Payment("Declined", id: "pay_someone_else");

        var status = await ReadAsync(harness, "Payment Received", payment);

        AssertPendingWithAWarning(harness, status, "answer is for another payment", CheckoutComSamples.PaymentId);
    }

    /// <summary>
    /// An answer for another page is pending with a warning, even when it says the page expired or was paid.
    /// </summary>
    /// <param name="pageStatus">The page status word of the other page.</param>
    [Theory]
    [InlineData("Expired")]
    [InlineData("Payment Received")]
    public async Task GetStatus_AnswerForAnotherPage_IsPendingWithAWarning(string pageStatus)
    {
        var harness = new GatewayHarness();
        var page = CheckoutComSamples.Page(pageStatus, id: "hpp_someone_else");
        harness.Handler.Reply(HttpMethod.Get, CheckoutComSamples.PagePath(), HttpStatusCode.OK, page);

        var status = await harness.Gateway.GetStatusAsync(CheckoutComSamples.PageId, default);

        AssertPendingWithAWarning(harness, status, "answer is for another page", CheckoutComSamples.PageId);
        Assert.Single(harness.Handler.Requests);
    }

    /// <summary>A page that says a payment was received but names none is pending with a warning.</summary>
    [Fact]
    public async Task GetStatus_ReceivedPageWithoutAPaymentId_IsPendingWithAWarning()
    {
        var harness = new GatewayHarness();

        var status = await ReadAsync(harness, "Payment Received", paymentId: null);

        AssertPendingWithAWarning(harness, status, "names no payment", CheckoutComSamples.PageId);
        Assert.Single(harness.Handler.Requests);
    }

    /// <summary>A page Checkout.com does not know is declined when no other mode holds it.</summary>
    [Fact]
    public async Task GetStatus_UnknownPage_IsDeclined()
    {
        var harness = new GatewayHarness(
            new Dictionary<string, string?> { [CheckoutComConfigKeys.ProductionSecretKey] = null });
        var error = CheckoutComSamples.Error("resource_not_found");
        harness.Handler.Reply(HttpMethod.Get, CheckoutComSamples.PagePath(), HttpStatusCode.NotFound, error);

        var status = await harness.Gateway.GetStatusAsync(CheckoutComSamples.PageId, default);

        Assert.Equal(GatewayPaymentState.Declined, status.State);
        Assert.Null(status.TransactionId);
        Assert.Single(harness.Handler.Requests);
    }

    /// <summary>A page unknown in this mode but known in the other is a setup mistake that is raised.</summary>
    [Fact]
    public async Task GetStatus_PageThatExistsInTheOtherMode_IsRaisedAsAModeMismatch()
    {
        var harness = new GatewayHarness();
        var path = CheckoutComSamples.PagePath();
        var missing = CheckoutComSamples.Error("resource_not_found");
        harness.Handler.Reply(HttpMethod.Get, path, HttpStatusCode.NotFound, missing, GatewayHarness.SandboxKey);
        harness.Handler.Reply(
            HttpMethod.Get,
            path,
            HttpStatusCode.OK,
            CheckoutComSamples.Page("Payment Received"),
            GatewayHarness.ProductionKey);

        var ex = await Assert.ThrowsAsync<CheckoutComRefusalException>(
            () => harness.Gateway.GetStatusAsync(CheckoutComSamples.PageId, default));

        Assert.Equal(CheckoutComRefusalKind.ModeMismatch, ex.Kind);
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
        harness.Handler.Reply(
            HttpMethod.Get,
            CheckoutComSamples.PagePath(),
            HttpStatusCode.NotFound,
            CheckoutComSamples.Error());

        var status = await harness.Gateway.GetStatusAsync(CheckoutComSamples.PageId, default);

        Assert.Equal(GatewayPaymentState.Declined, status.State);
        Assert.Equal(2, harness.Handler.Requests.Count);
    }

    /// <summary>
    /// When the look under the other mode's key is itself refused, it is raised, never read as a decline.
    /// </summary>
    [Fact]
    public async Task GetStatus_OtherModeLookRefused_IsRaisedNotDeclined()
    {
        var harness = new GatewayHarness();
        var path = CheckoutComSamples.PagePath();
        harness.Handler.Reply(
            HttpMethod.Get,
            path,
            HttpStatusCode.NotFound,
            CheckoutComSamples.Error(),
            GatewayHarness.SandboxKey);
        var refused = CheckoutComSamples.Error("unauthorized");
        harness.Handler.Reply(HttpMethod.Get, path, HttpStatusCode.Unauthorized, refused, GatewayHarness.ProductionKey);

        var ex = await Assert.ThrowsAsync<CheckoutComApiException>(
            () => harness.Gateway.GetStatusAsync(CheckoutComSamples.PageId, default));

        Assert.Equal(HttpStatusCode.Unauthorized, ex.Status);
    }

    /// <summary>
    /// Every refusal that is not a missing page, and an outage, is raised: none says anything about the payment.
    /// </summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="kind">The name of the kind it is raised as.</param>
    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, nameof(CheckoutComFailureKind.Refused))]
    [InlineData(HttpStatusCode.Forbidden, nameof(CheckoutComFailureKind.Refused))]
    [InlineData(HttpStatusCode.UnprocessableEntity, nameof(CheckoutComFailureKind.Refused))]
    [InlineData(HttpStatusCode.TooManyRequests, nameof(CheckoutComFailureKind.RateLimited))]
    [InlineData(HttpStatusCode.InternalServerError, nameof(CheckoutComFailureKind.ServerError))]
    [InlineData(HttpStatusCode.BadGateway, nameof(CheckoutComFailureKind.ServerError))]
    [InlineData(HttpStatusCode.ServiceUnavailable, nameof(CheckoutComFailureKind.ServerError))]
    public async Task GetStatus_AnyOtherFailureOfThePageRead_IsRaised(HttpStatusCode status, string kind)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, CheckoutComSamples.PagePath(), status, CheckoutComSamples.Error());

        var ex = await Assert.ThrowsAsync<CheckoutComApiException>(
            () => harness.Gateway.GetStatusAsync(CheckoutComSamples.PageId, default));

        Assert.Equal(status, ex.Status);
        Assert.Equal(Enum.Parse<CheckoutComFailureKind>(kind), ex.Kind);
    }

    /// <summary>A payment Checkout.com does not know although the page names it is unclear, so it is raised.</summary>
    [Fact]
    public async Task GetStatus_NamedPaymentNotFound_IsRaisedNotDeclined()
    {
        var harness = new GatewayHarness();
        var page = CheckoutComSamples.Page("Payment Received");
        harness.Handler.Reply(HttpMethod.Get, CheckoutComSamples.PagePath(), HttpStatusCode.OK, page);
        harness.Handler.Reply(
            HttpMethod.Get,
            CheckoutComSamples.PaymentPath(),
            HttpStatusCode.NotFound,
            CheckoutComSamples.Error());

        var ex = await Assert.ThrowsAsync<CheckoutComApiException>(
            () => harness.Gateway.GetStatusAsync(CheckoutComSamples.PageId, default));

        Assert.Equal(CheckoutComFailureKind.NotFound, ex.Kind);
    }

    /// <summary>A failure of the payment read is raised.</summary>
    [Fact]
    public async Task GetStatus_PaymentReadFails_IsRaised()
    {
        var harness = new GatewayHarness();
        var page = CheckoutComSamples.Page("Payment Received");
        var outage = CheckoutComSamples.Error();
        harness.Handler.Reply(HttpMethod.Get, CheckoutComSamples.PagePath(), HttpStatusCode.OK, page);
        harness.Handler.Reply(
            HttpMethod.Get,
            CheckoutComSamples.PaymentPath(),
            HttpStatusCode.ServiceUnavailable,
            outage);

        await Assert.ThrowsAsync<CheckoutComApiException>(
            () => harness.Gateway.GetStatusAsync(CheckoutComSamples.PageId, default));
    }

    /// <summary>An empty or missing order id is refused before any call.</summary>
    /// <param name="id">The id.</param>
    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public async Task GetStatus_BlankOrderId_IsRefusedBeforeAnyCall(string id)
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentException>(() => harness.Gateway.GetStatusAsync(id, default));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>Neither a key nor an answer body reaches a log line, whatever the outcome.</summary>
    [Fact]
    public async Task GetStatus_NeverLogsAKeyOrABody()
    {
        var harness = new GatewayHarness();
        var error = CheckoutComSamples.Error();
        harness.Handler.Reply(HttpMethod.Get, CheckoutComSamples.PagePath(), HttpStatusCode.InternalServerError, error);

        await Assert.ThrowsAsync<CheckoutComApiException>(
            () => harness.Gateway.GetStatusAsync(CheckoutComSamples.PageId, default));

        Assert.NotEmpty(harness.Logger.Entries);
        Assert.All(harness.Logger.Entries, entry =>
        {
            Assert.Equal(LogLevel.Warning, entry.Level);
            Assert.DoesNotContain(GatewayHarness.SandboxKey, entry.Message, StringComparison.Ordinal);
            Assert.DoesNotContain(GatewayHarness.ProductionKey, entry.Message, StringComparison.Ordinal);
            Assert.DoesNotContain(CheckoutComSamples.LeakMarker, entry.Message, StringComparison.Ordinal);
        });
    }
}
