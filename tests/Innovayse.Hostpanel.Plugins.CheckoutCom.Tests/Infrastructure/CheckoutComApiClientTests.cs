using System.Net;
using Hostpanel.Sdk.Plugins.Http;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Tests.Support;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Tests.Infrastructure;

/// <summary>
/// The HTTP client on its own: how it authorises a call, how it reads an answer, what a failure reveals, and when it
/// gives up on a call that does not answer.
/// </summary>
public sealed class CheckoutComApiClientTests
{
    /// <summary>A key that must never appear in an exception message or a log line.</summary>
    private const string Key = "sk_sbox_ClientTestKeyValue789";

    /// <summary>The API host the client under test is built for.</summary>
    private static readonly Uri Base = new("https://api.sandbox.checkout.com");

    /// <summary>Builds a client over a handler.</summary>
    /// <param name="handler">The handler standing in for Checkout.com.</param>
    /// <param name="logger">The logger the client writes to.</param>
    /// <param name="time">The clock the timeout runs on; the real one when not given.</param>
    /// <returns>The client.</returns>
    private static CheckoutComApiClient ClientOver(
        HttpMessageHandler handler,
        CapturingLogger<CheckoutComApiClientTests> logger,
        TimeProvider? time = null)
    {
        return new CheckoutComApiClient(new HttpClient(handler), Base, Key, logger, time ?? TimeProvider.System);
    }

    /// <summary>A read is sent to the host of the mode with the key as a Bearer token and no idempotency key.</summary>
    [Fact]
    public async Task GetPayment_IsAuthorisedWithTheSecretKeyAsABearerToken()
    {
        var handler = new FakeHttpMessageHandler();
        var path = CheckoutComSamples.PaymentPath();
        handler.Reply(HttpMethod.Get, path, HttpStatusCode.OK, CheckoutComSamples.Payment("Captured"));

        var payment = await ClientOver(handler, new()).GetPaymentAsync(CheckoutComSamples.PaymentId, default);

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
        var body = CheckoutComSamples.Payment("Captured", "2500", "EUR", "700");
        handler.Reply(HttpMethod.Get, CheckoutComSamples.PaymentPath(), HttpStatusCode.OK, body);

        var payment = await ClientOver(handler, new()).GetPaymentAsync(CheckoutComSamples.PaymentId, default);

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
        var path = CheckoutComSamples.RefundsPath();
        handler.Reply(HttpMethod.Post, path, HttpStatusCode.Accepted, CheckoutComSamples.Refund());

        var client = ClientOver(handler, new());
        var refund = await client.CreateRefundAsync(CheckoutComSamples.PaymentId, 500, "hp-key-1", default);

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
        var body = CheckoutComSamples.Actions(
            CheckoutComSamples.Action("act_1", "Refund", "hp-a"),
            CheckoutComSamples.Action("act_2", "Capture", null, false));
        handler.Reply(HttpMethod.Get, CheckoutComSamples.ActionsPath(), HttpStatusCode.OK, body);

        var actions = await ClientOver(handler, new()).ListActionsAsync(CheckoutComSamples.PaymentId, default);

        Assert.Equal(2, actions.Count);
        Assert.Equal(new CheckoutComAction("act_1", "Refund", "hp-a", true), actions[0]);
        Assert.Equal(new CheckoutComAction("act_2", "Capture", null, false), actions[1]);
    }

    /// <summary>A null entry in the actions list is dropped instead of failing the whole read.</summary>
    [Fact]
    public async Task ListActions_DropsNullEntries()
    {
        var handler = new FakeHttpMessageHandler();
        var body = CheckoutComSamples.Actions("null", CheckoutComSamples.Action("act_1", "Refund", "hp-a"));
        handler.Reply(HttpMethod.Get, CheckoutComSamples.ActionsPath(), HttpStatusCode.OK, body);

        var actions = await ClientOver(handler, new()).ListActionsAsync(CheckoutComSamples.PaymentId, default);

        Assert.Equal("act_1", Assert.Single(actions).Id);
    }

    /// <summary>An id that holds path characters cannot change the path of the call.</summary>
    [Fact]
    public async Task GetPayment_EscapesTheIdInThePath()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, "/payments/a%2Fb%3Fc", HttpStatusCode.OK, CheckoutComSamples.Payment("Captured"));

        await ClientOver(handler, new()).GetPaymentAsync("a/b?c", default);

        Assert.Equal("/payments/a%2Fb%3Fc", Assert.Single(handler.Requests).Path);
    }

    /// <summary>
    /// A refusal reports the operation, the status and the error type, and nothing of the body or the key.
    /// </summary>
    [Fact]
    public async Task Failure_ReportsOnlyTheOperationTheStatusAndTheErrorType()
    {
        var handler = new FakeHttpMessageHandler();
        var body = CheckoutComSamples.Error("refund_amount_exceeds_balance");
        handler.Reply(HttpMethod.Post, CheckoutComSamples.RefundsPath(), HttpStatusCode.UnprocessableEntity, body);
        var logger = new CapturingLogger<CheckoutComApiClientTests>();
        var client = ClientOver(handler, logger);

        var ex = await Assert.ThrowsAsync<CheckoutComApiException>(
            () => client.CreateRefundAsync(CheckoutComSamples.PaymentId, 500, "hp-key-1", default));

        Assert.Equal(CheckoutComFailureKind.Refused, ex.Kind);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, ex.Status);
        Assert.Equal("refund_amount_exceeds_balance", ex.ErrorType);
        Assert.Equal("Checkout.com create refund failed: HTTP 422 refund_amount_exceeds_balance.", ex.Message);
        Assert.DoesNotContain(CheckoutComSamples.LeakMarker, ex.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("req_synthetic", ex.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(Key, ex.ToString(), StringComparison.Ordinal);
        Assert.All(logger.Entries, entry => Assert.DoesNotContain(Key, entry.Message, StringComparison.Ordinal));
        Assert.All(
            logger.Entries,
            entry => Assert.DoesNotContain(CheckoutComSamples.LeakMarker, entry.Message, StringComparison.Ordinal));
    }

    /// <summary>
    /// The warning of a refusal names the operation, the status and the error type, and holds no secret.
    /// </summary>
    [Fact]
    public async Task Failure_WritesAWarningWithTheOperationTheStatusAndTheErrorType()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Get,
            CheckoutComSamples.PaymentPath(),
            HttpStatusCode.TooManyRequests,
            CheckoutComSamples.Error("too_many_requests"));
        var logger = new CapturingLogger<CheckoutComApiClientTests>();

        await Assert.ThrowsAsync<CheckoutComApiException>(
            () => ClientOver(handler, logger).GetPaymentAsync(CheckoutComSamples.PaymentId, default));

        var warning = Assert.Single(logger.Warnings);
        Assert.Equal("Checkout.com {Operation} answered HTTP {Status} {ErrorType}", warning.Template);
        Assert.Equal("Checkout.com get payment answered HTTP 429 too_many_requests", warning.Message);
    }

    /// <summary>
    /// An error type that is long or holds anything but lower case letters, digits and underscores is not reported.
    /// </summary>
    /// <param name="errorType">The error type the body carries.</param>
    [Theory]
    [InlineData("Request Invalid")]
    [InlineData("request-invalid")]
    [InlineData("request_invalid\nsecret")]
    [InlineData("")]
    public async Task Failure_WithAnErrorTypeOfAnotherShape_ReportsNoErrorType(string errorType)
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Get,
            CheckoutComSamples.PaymentPath(),
            HttpStatusCode.BadRequest,
            CheckoutComSamples.Error(errorType));

        var ex = await Assert.ThrowsAsync<CheckoutComApiException>(
            () => ClientOver(handler, new()).GetPaymentAsync(CheckoutComSamples.PaymentId, default));

        Assert.Null(ex.ErrorType);
        Assert.Equal("Checkout.com get payment failed: HTTP 400.", ex.Message);
    }

    /// <summary>An error type longer than 64 characters is not reported, and one of exactly 64 is.</summary>
    [Fact]
    public async Task Failure_ErrorTypeIsBoundedAtSixtyFourCharacters()
    {
        var handler = new FakeHttpMessageHandler();
        var path = CheckoutComSamples.PaymentPath();
        var longest = new string('a', 64);
        handler.Reply(HttpMethod.Get, path, HttpStatusCode.BadRequest, CheckoutComSamples.Error(longest));
        handler.Reply(HttpMethod.Get, path, HttpStatusCode.BadRequest, CheckoutComSamples.Error(longest + "a"));
        var client = ClientOver(handler, new());

        var exact = await Assert.ThrowsAsync<CheckoutComApiException>(
            () => client.GetPaymentAsync(CheckoutComSamples.PaymentId, default));
        var tooLong = await Assert.ThrowsAsync<CheckoutComApiException>(
            () => client.GetPaymentAsync(CheckoutComSamples.PaymentId, default));

        Assert.Equal(longest, exact.ErrorType);
        Assert.Null(tooLong.ErrorType);
    }

    /// <summary>
    /// The warning of a refusal whose answer names no error type ends after the status, with no trailing space.
    /// </summary>
    [Fact]
    public async Task Failure_WithoutAnErrorType_WritesAWarningWithoutATrailingSpace()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, CheckoutComSamples.PaymentPath(), HttpStatusCode.BadGateway, "<html></html>");
        var logger = new CapturingLogger<CheckoutComApiClientTests>();

        await Assert.ThrowsAsync<CheckoutComApiException>(
            () => ClientOver(handler, logger).GetPaymentAsync(CheckoutComSamples.PaymentId, default));

        var warning = Assert.Single(logger.Warnings);
        Assert.Equal("Checkout.com {Operation} answered HTTP {Status}", warning.Template);
        Assert.Equal("Checkout.com get payment answered HTTP 502", warning.Message);
    }

    /// <summary>A page Checkout.com does not know is answered as no page, not raised.</summary>
    [Fact]
    public async Task GetPaymentPage_NotFound_AnswersNull()
    {
        var handler = new FakeHttpMessageHandler();
        var missing = CheckoutComSamples.Error();
        handler.Reply(HttpMethod.Get, CheckoutComSamples.PagePath(), HttpStatusCode.NotFound, missing);

        var page = await ClientOver(handler, new()).GetPaymentPageAsync(CheckoutComSamples.PageId, default);

        Assert.Null(page);
    }

    /// <summary>Any other refusal of the page read is raised, never read as a missing page.</summary>
    [Fact]
    public async Task GetPaymentPage_OtherRefusal_IsRaised()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Get,
            CheckoutComSamples.PagePath(),
            HttpStatusCode.Unauthorized,
            CheckoutComSamples.Error("unauthorized"));

        var ex = await Assert.ThrowsAsync<CheckoutComApiException>(
            () => ClientOver(handler, new()).GetPaymentPageAsync(CheckoutComSamples.PageId, default));

        Assert.Equal(CheckoutComFailureKind.Refused, ex.Kind);
    }

    /// <summary>A missing resource is told apart from every other refusal by its kind.</summary>
    [Fact]
    public async Task Failure_NotFound_HasItsOwnKind()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Get,
            CheckoutComSamples.PaymentPath(),
            HttpStatusCode.NotFound,
            CheckoutComSamples.Error());

        var ex = await Assert.ThrowsAsync<CheckoutComApiException>(
            () => ClientOver(handler, new()).GetPaymentAsync(CheckoutComSamples.PaymentId, default));

        Assert.Equal(CheckoutComFailureKind.NotFound, ex.Kind);
    }

    /// <summary>An error page that is not JSON still reports the status.</summary>
    [Fact]
    public async Task Failure_WithAnHtmlBody_ReportsTheStatusAlone()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Get,
            CheckoutComSamples.PaymentPath(),
            HttpStatusCode.BadGateway,
            "<html>secret page</html>");

        var ex = await Assert.ThrowsAsync<CheckoutComApiException>(
            () => ClientOver(handler, new()).GetPaymentAsync(CheckoutComSamples.PaymentId, default));

        Assert.Equal(HttpStatusCode.BadGateway, ex.Status);
        Assert.Null(ex.ErrorType);
        Assert.Equal("Checkout.com get payment failed: HTTP 502.", ex.Message);
    }

    /// <summary>
    /// A success answer that is not the JSON the call promises is an unreadable answer with no status.
    /// </summary>
    /// <param name="body">The body.</param>
    [Theory]
    [InlineData("not json")]
    [InlineData("")]
    [InlineData("null")]
    public async Task Read_AnUnreadableSuccessBody_IsAnUnreadableFailureWithNoStatus(string body)
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, CheckoutComSamples.PaymentPath(), HttpStatusCode.OK, body);

        var ex = await Assert.ThrowsAsync<CheckoutComApiException>(
            () => ClientOver(handler, new()).GetPaymentAsync(CheckoutComSamples.PaymentId, default));

        Assert.Equal(CheckoutComFailureKind.Unreadable, ex.Kind);
        Assert.Null(ex.Status);
        Assert.Null(ex.InnerException);
    }

    /// <summary>
    /// A broken connection is a transport failure that does not repeat what the transport said, not in the message and
    /// not in the whole exception text a host or a logger prints, because the cause is not kept.
    /// </summary>
    [Fact]
    public async Task Transport_ABrokenConnection_IsATransportFailure()
    {
        var logger = new CapturingLogger<CheckoutComApiClientTests>();
        var client = ClientOver(new ThrowingHttpMessageHandler(), logger);

        var ex = await Assert.ThrowsAsync<CheckoutComApiException>(
            () => client.GetPaymentAsync(CheckoutComSamples.PaymentId, default));

        Assert.Equal(CheckoutComFailureKind.Transport, ex.Kind);
        Assert.Null(ex.Status);
        Assert.Null(ex.InnerException);
        Assert.DoesNotContain("connection_marker_secret", ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("connection_marker_secret", ex.ToString(), StringComparison.Ordinal);
        var warning = Assert.Single(logger.Warnings);
        Assert.Equal("Checkout.com {Operation} could not be reached: {Reason}", warning.Template);
        Assert.Equal("Checkout.com get payment could not be reached: Transport", warning.Message);
    }

    /// <summary>
    /// A body that breaks after the headers have arrived is a transport failure that keeps neither the cause nor its
    /// text, in the message, the exception text or the log.
    /// </summary>
    [Fact]
    public async Task Transport_ABodyThatBreaksWhileRead_IsATransportFailure()
    {
        var handler = new FakeHttpMessageHandler();
        handler.ReplyWith(
            HttpMethod.Get,
            CheckoutComSamples.PaymentPath(),
            new FakeReply(HttpStatusCode.OK, string.Empty, BodyReadFails: true));
        var logger = new CapturingLogger<CheckoutComApiClientTests>();

        var ex = await Assert.ThrowsAsync<CheckoutComApiException>(
            () => ClientOver(handler, logger).GetPaymentAsync(CheckoutComSamples.PaymentId, default));

        AssertBodyBreakIsReportedAsTransport(ex, logger, "Checkout.com get payment could not be reached: Transport");
    }

    /// <summary>A refund whose answer breaks while read is reported the same way, and sent once.</summary>
    [Fact]
    public async Task Transport_ARefundBodyThatBreaksWhileRead_IsATransportFailure()
    {
        var handler = new FakeHttpMessageHandler();
        handler.ReplyWith(
            HttpMethod.Post,
            CheckoutComSamples.RefundsPath(),
            new FakeReply(HttpStatusCode.Accepted, string.Empty, BodyReadFails: true));
        var logger = new CapturingLogger<CheckoutComApiClientTests>();

        var ex = await Assert.ThrowsAsync<CheckoutComApiException>(
            () => ClientOver(handler, logger)
                .CreateRefundAsync(CheckoutComSamples.PaymentId, 500, "hp-key-1", default));

        Assert.Single(handler.Requests);
        AssertBodyBreakIsReportedAsTransport(
            ex,
            logger,
            "Checkout.com create refund could not be reached: Transport");
    }

    /// <summary>Checks that a broken body was reported as a bare transport failure.</summary>
    /// <param name="ex">The exception the client raised.</param>
    /// <param name="logger">The logger the client wrote to.</param>
    /// <param name="expectedLog">The one warning that must have been written.</param>
    private static void AssertBodyBreakIsReportedAsTransport(
        CheckoutComApiException ex,
        CapturingLogger<CheckoutComApiClientTests> logger,
        string expectedLog)
    {
        Assert.Equal(CheckoutComFailureKind.Transport, ex.Kind);
        Assert.Null(ex.InnerException);
        Assert.DoesNotContain(FailingReadStream.ConnectionDetail, ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(FailingReadStream.ConnectionDetail, ex.ToString(), StringComparison.Ordinal);
        var warning = Assert.Single(logger.Warnings);
        Assert.Equal(expectedLog, warning.Message);
        Assert.DoesNotContain(FailingReadStream.ConnectionDetail, warning.Message, StringComparison.Ordinal);
    }

    /// <summary>A call that is not answered within 30 seconds on the clock of the client is a timeout.</summary>
    [Fact]
    public async Task Timeout_ACallNobodyAnswers_IsATimeoutAfterThirtySeconds()
    {
        var time = new FakeTimeProvider();
        var logger = new CapturingLogger<CheckoutComApiClientTests>();
        var client = ClientOver(new HangingHttpMessageHandler(), logger, time);

        var call = client.GetPaymentAsync(CheckoutComSamples.PaymentId, default);
        time.Advance(TimeSpan.FromSeconds(29));
        Assert.False(call.IsCompleted);
        time.Advance(TimeSpan.FromSeconds(2));
        var ex = await Assert.ThrowsAsync<CheckoutComApiException>(() => call);

        Assert.Equal(CheckoutComFailureKind.Timeout, ex.Kind);
        Assert.Null(ex.Status);
        Assert.Null(ex.InnerException);
        Assert.Equal("Checkout.com get payment failed: timed out.", ex.Message);
        var warning = Assert.Single(logger.Warnings);
        Assert.Equal("Checkout.com {Operation} timed out", warning.Template);
        Assert.Equal("Checkout.com get payment timed out", warning.Message);
    }

    /// <summary>A cancellation the caller asked for stays a cancellation and is not turned into a failure.</summary>
    [Fact]
    public async Task Cancellation_ByTheCaller_IsNotWrapped()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Get,
            CheckoutComSamples.PaymentPath(),
            HttpStatusCode.OK,
            CheckoutComSamples.Payment("Captured"));
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => ClientOver(handler, new()).GetPaymentAsync(CheckoutComSamples.PaymentId, cts.Token));
    }

    /// <summary>
    /// The HTTP client the plugin sends on does not follow a redirect, which is the rule a host of 3.7.0 or later keeps
    /// for the client it gives a payment plugin; the SDK contract check proves it against a local listener.
    /// </summary>
    /// <returns>A task that completes when the check has run.</returns>
    [Fact]
    public async Task HttpClient_RedirectAnswer_IsNotFollowed()
    {
        await PluginHttpContract.AssertRedirectIsNotFollowedAsync(
            () => new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }));
    }

    /// <summary>A blank key cannot build a client.</summary>
    [Fact]
    public void Constructor_BlankKey_IsRefused()
    {
        using var http = new HttpClient();
        var logger = new CapturingLogger<CheckoutComApiClientTests>();

        Assert.Throws<ArgumentException>(() => new CheckoutComApiClient(http, Base, " ", logger, TimeProvider.System));
    }

    /// <summary>The warnings the client writes are at the warning level, so a test can find them.</summary>
    [Fact]
    public async Task Failure_WarningsAreAtTheWarningLevel()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Get,
            CheckoutComSamples.PaymentPath(),
            HttpStatusCode.Forbidden,
            CheckoutComSamples.Error());
        var logger = new CapturingLogger<CheckoutComApiClientTests>();

        await Assert.ThrowsAsync<CheckoutComApiException>(
            () => ClientOver(handler, logger).GetPaymentAsync(CheckoutComSamples.PaymentId, default));

        Assert.Equal(LogLevel.Warning, Assert.Single(logger.Entries).Level);
    }

    /// <summary>
    /// A failure status is told apart by its kind: not found, too many calls, an outage on Checkout.com's side, or a
    /// refusal, so a caller can tell a retry later from a permanent refusal without reading a message.
    /// </summary>
    /// <param name="status">The HTTP status of the failure answer.</param>
    /// <param name="kind">The name of the kind it must be raised as.</param>
    [Theory]
    [InlineData(HttpStatusCode.BadRequest, nameof(CheckoutComFailureKind.Refused))]
    [InlineData(HttpStatusCode.Unauthorized, nameof(CheckoutComFailureKind.Refused))]
    [InlineData(HttpStatusCode.Conflict, nameof(CheckoutComFailureKind.Refused))]
    [InlineData(HttpStatusCode.UnprocessableEntity, nameof(CheckoutComFailureKind.Refused))]
    [InlineData(HttpStatusCode.NotFound, nameof(CheckoutComFailureKind.NotFound))]
    [InlineData(HttpStatusCode.TooManyRequests, nameof(CheckoutComFailureKind.RateLimited))]
    [InlineData(HttpStatusCode.InternalServerError, nameof(CheckoutComFailureKind.ServerError))]
    [InlineData(HttpStatusCode.BadGateway, nameof(CheckoutComFailureKind.ServerError))]
    [InlineData(HttpStatusCode.ServiceUnavailable, nameof(CheckoutComFailureKind.ServerError))]
    public async Task Failure_StatusDecidesTheKind(HttpStatusCode status, string kind)
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, CheckoutComSamples.PaymentPath(), status, CheckoutComSamples.Error());

        var ex = await Assert.ThrowsAsync<CheckoutComApiException>(
            () => ClientOver(handler, new()).GetPaymentAsync(CheckoutComSamples.PaymentId, default));

        Assert.Equal(Enum.Parse<CheckoutComFailureKind>(kind), ex.Kind);
        Assert.Equal(status, ex.Status);
        Assert.Equal($"Checkout.com get payment failed: HTTP {(int)status} request_invalid.", ex.Message);
    }

    /// <summary>
    /// An answer longer than the limit is refused whatever its status and whether or not it announces its length. The
    /// body is otherwise a good payment, so only its size can make the client refuse it.
    /// </summary>
    /// <param name="status">The HTTP status of the oversized answer.</param>
    /// <param name="announcesLength">Whether the answer announces the length of its body.</param>
    [Theory]
    [InlineData(HttpStatusCode.OK, true)]
    [InlineData(HttpStatusCode.OK, false)]
    [InlineData(HttpStatusCode.InternalServerError, true)]
    [InlineData(HttpStatusCode.InternalServerError, false)]
    public async Task Answer_OverTheLimit_IsTooLarge(HttpStatusCode status, bool announcesLength)
    {
        var handler = new FakeHttpMessageHandler();
        var body = CheckoutComSamples.PadTo(
            CheckoutComSamples.Payment("Captured"),
            CheckoutComApiClient.MaxResponseBytes + 1);
        handler.ReplyWith(
            HttpMethod.Get,
            CheckoutComSamples.PaymentPath(),
            new FakeReply(status, body, AnnouncesLength: announcesLength));

        var ex = await Assert.ThrowsAsync<CheckoutComApiException>(
            () => ClientOver(handler, new()).GetPaymentAsync(CheckoutComSamples.PaymentId, default));

        Assert.Equal(CheckoutComFailureKind.TooLarge, ex.Kind);
        Assert.Equal(status, ex.Status);
        Assert.Equal("Checkout.com get payment failed: the answer was too large.", ex.Message);
    }

    /// <summary>An answer exactly as long as the limit is still read, whether or not it announces its length.</summary>
    /// <param name="announcesLength">Whether the answer announces the length of its body.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Answer_AtTheLimit_IsRead(bool announcesLength)
    {
        var handler = new FakeHttpMessageHandler();
        var body = CheckoutComSamples.PadTo(
            CheckoutComSamples.Payment("Captured"),
            CheckoutComApiClient.MaxResponseBytes);
        handler.ReplyWith(
            HttpMethod.Get,
            CheckoutComSamples.PaymentPath(),
            new FakeReply(HttpStatusCode.OK, body, AnnouncesLength: announcesLength));

        var payment = await ClientOver(handler, new()).GetPaymentAsync(CheckoutComSamples.PaymentId, default);

        Assert.Equal(CheckoutComSamples.PaymentId, payment.Id);
    }

    /// <summary>
    /// An answer that says it came from another host, as after a redirect, or over plain http, is never read or
    /// believed, though its body is a good payment.
    /// </summary>
    /// <param name="finalAddress">The address the answer says it came from.</param>
    [Theory]
    [InlineData("https://evil.example.test/payments/pay_synthetic_1")]
    [InlineData("https://api.sandbox.checkout.com.evil.example.test/payments/pay_synthetic_1")]
    [InlineData("https://api.checkout.com/payments/pay_synthetic_1")]
    [InlineData("http://api.sandbox.checkout.com/payments/pay_synthetic_1")]
    public async Task Answer_FromAnotherAddress_IsRedirectedAway(string finalAddress)
    {
        var handler = new FakeHttpMessageHandler();
        handler.ReplyWith(
            HttpMethod.Get,
            CheckoutComSamples.PaymentPath(),
            new FakeReply(HttpStatusCode.OK, CheckoutComSamples.Payment("Captured"), new Uri(finalAddress)));
        var logger = new CapturingLogger<CheckoutComApiClientTests>();

        var ex = await Assert.ThrowsAsync<CheckoutComApiException>(
            () => ClientOver(handler, logger).GetPaymentAsync(CheckoutComSamples.PaymentId, default));

        Assert.Equal(CheckoutComFailureKind.RedirectedAway, ex.Kind);
        Assert.Equal(HttpStatusCode.OK, ex.Status);
        Assert.Equal("Checkout.com get payment failed: the answer came from another address.", ex.Message);
        Assert.DoesNotContain(Key, ex.ToString(), StringComparison.Ordinal);
        Assert.Single(logger.Warnings);
    }

    /// <summary>An answer that does not say which request it answers cannot be vouched for, so it is refused.</summary>
    [Fact]
    public async Task Answer_WithoutItsRequest_IsRedirectedAway()
    {
        var handler = new FakeHttpMessageHandler();
        handler.ReplyWith(
            HttpMethod.Get,
            CheckoutComSamples.PaymentPath(),
            new FakeReply(HttpStatusCode.OK, CheckoutComSamples.Payment("Captured"), KnowsItsRequest: false));

        var ex = await Assert.ThrowsAsync<CheckoutComApiException>(
            () => ClientOver(handler, new()).GetPaymentAsync(CheckoutComSamples.PaymentId, default));

        Assert.Equal(CheckoutComFailureKind.RedirectedAway, ex.Kind);
    }

    /// <summary>
    /// A request id that is not a valid header value stops the refund before anything is sent, instead of sending the
    /// refund without its idempotency key.
    /// </summary>
    [Fact]
    public async Task CreateRefund_WithAnIdThatIsNotAHeaderValue_SendsNothing()
    {
        var handler = new FakeHttpMessageHandler();
        var path = CheckoutComSamples.RefundsPath();
        handler.Reply(HttpMethod.Post, path, HttpStatusCode.Accepted, CheckoutComSamples.Refund());
        var client = ClientOver(handler, new());

        await Assert.ThrowsAsync<FormatException>(
            () => client.CreateRefundAsync(CheckoutComSamples.PaymentId, 500, "hp-key\nbad", default));

        Assert.Empty(handler.Requests);
    }

    /// <summary>
    /// A member that differs from the documented name only in case is not read, so an answer of another shape never
    /// reads as the expected one.
    /// </summary>
    [Fact]
    public async Task GetPayment_MembersInAnotherCase_AreNotRead()
    {
        var handler = new FakeHttpMessageHandler();
        var body = "{ \"ID\": \"pay_synthetic_1\", \"STATUS\": \"Captured\", \"Amount\": 2500 }";
        handler.Reply(HttpMethod.Get, CheckoutComSamples.PaymentPath(), HttpStatusCode.OK, body);

        var payment = await ClientOver(handler, new()).GetPaymentAsync(CheckoutComSamples.PaymentId, default);

        Assert.Null(payment.Id);
        Assert.Null(payment.Status);
        Assert.Null(payment.AmountMinor);
    }

    /// <summary>A void is sent with the idempotency key header and the same text as its reference.</summary>
    [Fact]
    public async Task CreateVoid_SendsTheIdempotencyKeyAndTheReference()
    {
        var handler = new FakeHttpMessageHandler();
        var path = CheckoutComSamples.VoidsPath();
        handler.Reply(HttpMethod.Post, path, HttpStatusCode.Accepted, CheckoutComSamples.Void());

        var client = ClientOver(handler, new());
        var voided = await client.CreateVoidAsync(CheckoutComSamples.PaymentId, "hp-key-1", default);

        var request = Assert.Single(handler.Requests);
        Assert.Equal(CheckoutComSamples.VoidsPath(), request.Path);
        Assert.Equal("hp-key-1", request.Headers["Cko-Idempotency-Key"]);
        Assert.Contains("\"reference\":\"hp-key-1\"", request.Body, StringComparison.Ordinal);
        Assert.Equal("act_synthetic_void", voided.ActionId);
    }

    /// <summary>A void refused by Checkout.com is a typed failure that holds no body of the answer.</summary>
    [Fact]
    public async Task CreateVoid_Refused_IsATypedFailureWithoutTheBody()
    {
        var handler = new FakeHttpMessageHandler();
        var path = CheckoutComSamples.VoidsPath();
        handler.Reply(HttpMethod.Post, path, HttpStatusCode.UnprocessableEntity, CheckoutComSamples.Error());

        var ex = await Assert.ThrowsAsync<CheckoutComApiException>(
            () => ClientOver(handler, new()).CreateVoidAsync(CheckoutComSamples.PaymentId, "hp-key-1", default));

        Assert.Equal(CheckoutComFailureKind.Refused, ex.Kind);
        Assert.DoesNotContain(CheckoutComSamples.LeakMarker, ex.Message, StringComparison.Ordinal);
    }
}
