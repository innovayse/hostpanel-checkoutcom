using System.Net;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Tests.Application;

/// <summary>
/// Refunding a payment: safe to repeat, fail closed when a repeat cannot be told from a new refund, and never reported
/// as done when it did not happen.
/// </summary>
public sealed class CheckoutComRefundTests
{
    /// <summary>The host's refund id every test uses unless it says otherwise.</summary>
    private const string RefundId = "refund-1";

    /// <summary>The id of the refund action Checkout.com answers.</summary>
    private const string ActionId = "act_synthetic_refund";

    /// <summary>The path of the actions list, which a retry reads.</summary>
    private static readonly string ActionsPath = CheckoutComSamples.ActionsPath();

    /// <summary>The path of the refund call.</summary>
    private static readonly string RefundsPath = CheckoutComSamples.RefundsPath();

    /// <summary>Serves a page that was paid and the payment made on it.</summary>
    /// <param name="harness">The harness.</param>
    /// <param name="paymentStatus">The payment status word.</param>
    /// <param name="refundedJson">
    /// The total refunded as a raw JSON token; <see langword="null"/> leaves the balances out.
    /// </param>
    private static void ServePaid(GatewayHarness harness, string paymentStatus = "Captured", string? refundedJson = "0")
    {
        var page = CheckoutComSamples.Page("Payment Received");
        var payment = CheckoutComSamples.Payment(paymentStatus, "2500", "EUR", refundedJson);
        harness.Handler.Reply(HttpMethod.Get, CheckoutComSamples.PagePath(), HttpStatusCode.OK, page);
        harness.Handler.Reply(HttpMethod.Get, CheckoutComSamples.PaymentPath(), HttpStatusCode.OK, payment);
    }

    /// <summary>Serves the actions list of the payment.</summary>
    /// <param name="harness">The harness.</param>
    /// <param name="actions">
    /// The actions of the payment, each from <see cref="CheckoutComSamples.Action(string, string, string?, bool)"/>.
    /// </param>
    private static void ServeActions(GatewayHarness harness, params string[] actions)
    {
        harness.Handler.Reply(HttpMethod.Get, ActionsPath, HttpStatusCode.OK, CheckoutComSamples.Actions(actions));
    }

    /// <summary>Serves the answer of an accepted refund.</summary>
    /// <param name="harness">The harness.</param>
    private static void AcceptRefund(GatewayHarness harness)
    {
        var answer = CheckoutComSamples.Refund(ActionId);
        harness.Handler.Reply(HttpMethod.Post, RefundsPath, HttpStatusCode.Accepted, answer);
    }

    /// <summary>Serves a paid page and payment, the actions list and an accepted refund.</summary>
    /// <param name="harness">The harness.</param>
    /// <param name="paymentStatus">The payment status word.</param>
    /// <param name="refundedJson">
    /// The total refunded as a raw JSON token; <see langword="null"/> leaves the balances out.
    /// </param>
    /// <param name="actions">The actions of the payment.</param>
    private static void Serve(
        GatewayHarness harness,
        string paymentStatus = "Captured",
        string? refundedJson = "0",
        params string[] actions)
    {
        ServePaid(harness, paymentStatus, refundedJson);
        ServeActions(harness, actions);
        AcceptRefund(harness);
    }

    /// <summary>Builds the instruction of a refund of 5.00.</summary>
    /// <param name="refundId">The host's refund id.</param>
    /// <param name="alreadyRefundedMinor">What the host recorded as refunded before.</param>
    /// <param name="amountMinor">The amount to refund.</param>
    /// <returns>The instruction.</returns>
    private static RefundInstruction Instruction(
        string refundId = RefundId,
        long alreadyRefundedMinor = 0,
        long amountMinor = 500)
    {
        return new RefundInstruction(CheckoutComSamples.PageId, amountMinor, refundId, alreadyRefundedMinor);
    }

    /// <summary>Gets the refund calls the fake received.</summary>
    /// <param name="harness">The harness.</param>
    /// <returns>The POST requests, in order.</returns>
    private static List<RecordedRequest> Posts(GatewayHarness harness)
    {
        return harness.Handler.Requests.Where(r => r.Method == HttpMethod.Post).ToList();
    }

    /// <summary>
    /// The refund is sent to the payment made on the page, with the host id as the idempotency key and as the
    /// reference, and its action id is the answer.
    /// </summary>
    [Fact]
    public async Task Refund_SendsTheRefundUnderTheHostIdAndReturnsTheActionId()
    {
        var harness = new GatewayHarness();
        Serve(harness);

        var reference = await harness.Gateway.RefundAsync(Instruction(), default);

        Assert.Equal(ActionId, reference);
        var request = Assert.Single(Posts(harness));
        var expectedId = CheckoutComRequestIds.ForRefund(RefundId);
        Assert.Equal(RefundsPath, request.Path);
        Assert.Equal(expectedId, request.Headers["Cko-Idempotency-Key"]);
        using var body = JsonDocument.Parse(request.Body);
        Assert.Equal(500L, body.RootElement.GetProperty("amount").GetInt64());
        Assert.Equal(expectedId, body.RootElement.GetProperty("reference").GetString());
        Assert.Equal("Bearer " + GatewayHarness.SandboxKey, request.Headers["Authorization"]);
    }

    /// <summary>The same host id gives the same key on every call and another id gives another key.</summary>
    [Fact]
    public async Task Refund_KeyFollowsTheHostRefundId()
    {
        var harness = new GatewayHarness();
        Serve(harness);

        await harness.Gateway.RefundAsync(Instruction("refund-1"), default);
        await harness.Gateway.RefundAsync(Instruction("refund-1"), default);
        await harness.Gateway.RefundAsync(Instruction("refund-2"), default);

        var keys = Posts(harness).Select(r => r.Headers["Cko-Idempotency-Key"]).ToArray();
        Assert.Equal(3, keys.Length);
        Assert.Equal(keys[0], keys[1]);
        Assert.NotEqual(keys[0], keys[2]);
    }

    /// <summary>A payment that was refunded in part is still refundable.</summary>
    [Fact]
    public async Task Refund_OfAPartiallyRefundedPayment_IsSent()
    {
        var harness = new GatewayHarness();
        Serve(harness, "Partially Refunded", "300");

        var reference = await harness.Gateway.RefundAsync(Instruction(alreadyRefundedMinor: 300), default);

        Assert.Equal(ActionId, reference);
    }

    /// <summary>
    /// A retry finds the approved refund made under the host id and answers its id without a second one.
    /// </summary>
    [Fact]
    public async Task Refund_Retry_AnswersTheEarlierRefundAndSendsNothing()
    {
        var harness = new GatewayHarness();
        var earlier = CheckoutComSamples.Action("act_earlier", "Refund", CheckoutComRequestIds.ForRefund(RefundId));
        Serve(harness, "Partially Refunded", "500", earlier);

        var reference = await harness.Gateway.RefundAsync(Instruction(), default);

        Assert.Equal("act_earlier", reference);
        Assert.Empty(Posts(harness));
    }

    /// <summary>
    /// A refund that was not approved, an action of another type and a refund made under another reference are not an
    /// earlier refund of this id.
    /// </summary>
    [Fact]
    public async Task Refund_ActionsThatAreNotThisRefund_AreIgnored()
    {
        var harness = new GatewayHarness();
        var mine = CheckoutComRequestIds.ForRefund(RefundId);
        Serve(
            harness,
            "Captured",
            "0",
            CheckoutComSamples.Action("act_declined", "Refund", mine, approved: false),
            CheckoutComSamples.Action("act_capture", "Capture", mine),
            CheckoutComSamples.Action("act_other", "Refund", CheckoutComRequestIds.ForRefund("refund-9")),
            CheckoutComSamples.Action("act_none", "Refund", null),
            "null");

        var reference = await harness.Gateway.RefundAsync(Instruction(), default);

        Assert.Equal(ActionId, reference);
        Assert.Single(Posts(harness));
    }

    /// <summary>
    /// When the total refunded does not read, nothing is sent and the actions are not even asked for.
    /// </summary>
    /// <param name="refundedJson">The raw JSON total, <see langword="null"/> for balances that are missing.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("null")]
    [InlineData("\"0\"")]
    [InlineData("0.5")]
    [InlineData("1e2")]
    [InlineData("-1")]
    [InlineData("9223372036854775808")]
    public async Task Refund_UnreadableRefundedTotal_ThrowsAndSendsNothing(string? refundedJson)
    {
        var harness = new GatewayHarness();
        Serve(harness, "Captured", refundedJson);

        var ex = await Assert.ThrowsAsync<CheckoutComRefusalException>(
            () => harness.Gateway.RefundAsync(Instruction(), default));

        Assert.Equal(CheckoutComRefusalKind.RefundedTotalUnreadable, ex.Kind);
        Assert.Contains("cannot be read", ex.Message, StringComparison.Ordinal);
        Assert.Empty(Posts(harness));
        Assert.DoesNotContain(harness.Handler.Requests, r => r.Path == ActionsPath);
    }

    /// <summary>
    /// When the total already covers this refund and no refund carries the host id, a retry cannot be told from a new
    /// refund, so nothing is sent.
    /// </summary>
    [Fact]
    public async Task Refund_TotalAlreadyCoversTheRefundWithoutAMatchingAction_ThrowsAndSendsNothing()
    {
        var harness = new GatewayHarness();
        Serve(harness, "Partially Refunded", "500");

        var ex = await Assert.ThrowsAsync<CheckoutComRefusalException>(
            () => harness.Gateway.RefundAsync(Instruction(), default));

        Assert.Equal(CheckoutComRefusalKind.RetryAmbiguous, ex.Kind);
        Assert.Contains("cannot be told from a new refund", ex.Message, StringComparison.Ordinal);
        Assert.Empty(Posts(harness));
    }

    /// <summary>
    /// A total that does not yet cover this refund lets it through, the host's earlier refunds counted off.
    /// </summary>
    [Fact]
    public async Task Refund_TotalThatIsNotYetThisRefund_IsSent()
    {
        var harness = new GatewayHarness();
        Serve(harness, "Partially Refunded", "800");

        var reference = await harness.Gateway.RefundAsync(
            Instruction(alreadyRefundedMinor: 400, amountMinor: 500),
            default);

        Assert.Equal(ActionId, reference);
    }

    /// <summary>
    /// A host record as large as a long, against a small total, neither overflows nor blocks the refund.
    /// </summary>
    [Fact]
    public async Task Refund_HugeAlreadyRefunded_DoesNotOverflow()
    {
        var harness = new GatewayHarness();
        Serve(harness, "Partially Refunded", "5");

        var instruction = Instruction(alreadyRefundedMinor: long.MaxValue, amountMinor: long.MaxValue);
        var reference = await harness.Gateway.RefundAsync(instruction, default);

        Assert.Equal(ActionId, reference);
    }

    /// <summary>A payment that is not paid is never refunded.</summary>
    /// <param name="status">The payment status word.</param>
    [Theory]
    [InlineData("Pending")]
    [InlineData("Authorized")]
    [InlineData("Declined")]
    [InlineData("Voided")]
    [InlineData("A Brand New Status")]
    [InlineData("Voided,Pending")]
    public async Task Refund_OfAPaymentThatIsNotPaid_ThrowsAndSendsNothing(string status)
    {
        var harness = new GatewayHarness();
        Serve(harness, status);

        var ex = await Assert.ThrowsAsync<CheckoutComRefusalException>(
            () => harness.Gateway.RefundAsync(Instruction(), default));

        Assert.Equal(CheckoutComRefusalKind.NotPaid, ex.Kind);
        Assert.Contains("not paid", ex.Message, StringComparison.Ordinal);
        Assert.Empty(Posts(harness));
    }

    /// <summary>A page nobody paid is never refunded.</summary>
    /// <param name="pageStatus">The page status word.</param>
    /// <param name="paymentId">The payment id the page names, <see langword="null"/> for none.</param>
    [Theory]
    [InlineData("Payment Pending", null)]
    [InlineData("Payment Received", null)]
    [InlineData("Expired", CheckoutComSamples.PaymentId)]
    public async Task Refund_OfAPageThatHoldsNoPayment_ThrowsAndSendsNothing(string pageStatus, string? paymentId)
    {
        var harness = new GatewayHarness();
        var page = CheckoutComSamples.Page(pageStatus, paymentId);
        harness.Handler.Reply(HttpMethod.Get, CheckoutComSamples.PagePath(), HttpStatusCode.OK, page);

        var ex = await Assert.ThrowsAsync<CheckoutComRefusalException>(
            () => harness.Gateway.RefundAsync(Instruction(), default));

        Assert.Equal(CheckoutComRefusalKind.NoPaymentOnPage, ex.Kind);
        Assert.Empty(Posts(harness));
        Assert.Single(harness.Handler.Requests);
    }

    /// <summary>
    /// A page Checkout.com does not know in either mode is refused as an unknown page, not as a page without a
    /// payment, and nothing is sent.
    /// </summary>
    [Fact]
    public async Task Refund_OfAPageCheckoutDoesNotKnow_ThrowsPageUnknownAndSendsNothing()
    {
        var harness = new GatewayHarness();
        var missing = CheckoutComSamples.Error("resource_not_found");
        harness.Handler.Reply(HttpMethod.Get, CheckoutComSamples.PagePath(), HttpStatusCode.NotFound, missing);

        var ex = await Assert.ThrowsAsync<CheckoutComRefusalException>(
            () => harness.Gateway.RefundAsync(Instruction(), default));

        Assert.Equal(CheckoutComRefusalKind.PageUnknown, ex.Kind);
        Assert.Contains("not known to Checkout.com", ex.Message, StringComparison.Ordinal);
        Assert.Empty(Posts(harness));
        Assert.Equal(2, harness.Handler.Requests.Count);
    }

    /// <summary>
    /// A page made in the other mode is refused as a mode mismatch, which tells the administrator what to fix, and
    /// nothing is sent.
    /// </summary>
    [Fact]
    public async Task Refund_OfAPageThatExistsInTheOtherMode_ThrowsAModeMismatchAndSendsNothing()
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
            () => harness.Gateway.RefundAsync(Instruction(), default));

        Assert.Equal(CheckoutComRefusalKind.ModeMismatch, ex.Kind);
        Assert.Contains("production mode", ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(GatewayHarness.ProductionKey, ex.Message, StringComparison.Ordinal);
        Assert.Empty(Posts(harness));
    }

    /// <summary>
    /// An unknown page with no usable key of the other mode is refused as unknown after one call: no look is possible.
    /// </summary>
    [Fact]
    public async Task Refund_OfAnUnknownPageWithoutAKeyOfTheOtherMode_MakesOneCall()
    {
        var harness = new GatewayHarness(
            new Dictionary<string, string?> { [CheckoutComConfigKeys.ProductionSecretKey] = null });
        var missing = CheckoutComSamples.Error("resource_not_found");
        harness.Handler.Reply(HttpMethod.Get, CheckoutComSamples.PagePath(), HttpStatusCode.NotFound, missing);

        var ex = await Assert.ThrowsAsync<CheckoutComRefusalException>(
            () => harness.Gateway.RefundAsync(Instruction(), default));

        Assert.Equal(CheckoutComRefusalKind.PageUnknown, ex.Kind);
        Assert.Single(harness.Handler.Requests);
    }

    /// <summary>A page answer for another page is never refunded.</summary>
    [Fact]
    public async Task Refund_AnswerForAnotherPage_ThrowsAndSendsNothing()
    {
        var harness = new GatewayHarness();
        var page = CheckoutComSamples.Page("Payment Received", CheckoutComSamples.PaymentId, "hpp_someone_else");
        harness.Handler.Reply(HttpMethod.Get, CheckoutComSamples.PagePath(), HttpStatusCode.OK, page);

        var ex = await Assert.ThrowsAsync<CheckoutComRefusalException>(
            () => harness.Gateway.RefundAsync(Instruction(), default));

        Assert.Equal(CheckoutComRefusalKind.AnswerForAnotherResource, ex.Kind);
        Assert.Empty(Posts(harness));
    }

    /// <summary>A payment answer for another payment than the page names is never refunded.</summary>
    [Fact]
    public async Task Refund_AnswerForAnotherPayment_ThrowsAndSendsNothing()
    {
        var harness = new GatewayHarness();
        var page = CheckoutComSamples.Page("Payment Received");
        var payment = CheckoutComSamples.Payment("Captured", id: "pay_someone_else");
        harness.Handler.Reply(HttpMethod.Get, CheckoutComSamples.PagePath(), HttpStatusCode.OK, page);
        harness.Handler.Reply(HttpMethod.Get, CheckoutComSamples.PaymentPath(), HttpStatusCode.OK, payment);

        var ex = await Assert.ThrowsAsync<CheckoutComRefusalException>(
            () => harness.Gateway.RefundAsync(Instruction(), default));

        Assert.Equal(CheckoutComRefusalKind.AnswerForAnotherResource, ex.Kind);
        Assert.Empty(Posts(harness));
    }

    /// <summary>
    /// An answer to the refund that names no refund action is a refusal, never a refund reported as done, and the
    /// warning names the payment.
    /// </summary>
    [Fact]
    public async Task Refund_AnswerWithoutAnActionId_IsRefusedWithAWarning()
    {
        var harness = new GatewayHarness();
        ServePaid(harness);
        ServeActions(harness);
        harness.Handler.Reply(HttpMethod.Post, RefundsPath, HttpStatusCode.Accepted, CheckoutComSamples.Refund(null));

        var ex = await Assert.ThrowsAsync<CheckoutComRefusalException>(
            () => harness.Gateway.RefundAsync(Instruction(), default));

        Assert.Equal(CheckoutComRefusalKind.MissingActionId, ex.Kind);
        var warning = Assert.Single(harness.Logger.Warnings);
        Assert.Equal("Checkout.com refund of payment {PaymentId} came back without a refund id", warning.Template);
        Assert.Contains(CheckoutComSamples.PaymentId, warning.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(GatewayHarness.SandboxKey, warning.Message, StringComparison.Ordinal);
    }

    /// <summary>A refusal of the refund is raised with its status.</summary>
    [Fact]
    public async Task Refund_RefusedByCheckoutCom_IsRaisedWithTheStatus()
    {
        var harness = new GatewayHarness();
        ServePaid(harness);
        ServeActions(harness);
        var error = CheckoutComSamples.Error("refund_amount_exceeds_balance");
        harness.Handler.Reply(HttpMethod.Post, RefundsPath, HttpStatusCode.UnprocessableEntity, error);

        var ex = await Assert.ThrowsAsync<CheckoutComApiException>(
            () => harness.Gateway.RefundAsync(Instruction(), default));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, ex.Status);
        Assert.Equal("refund_amount_exceeds_balance", ex.ErrorType);
    }

    /// <summary>A failure of the payment look-up is raised and nothing is sent.</summary>
    [Fact]
    public async Task Refund_PaymentReadFails_ThrowsAndSendsNothing()
    {
        var harness = new GatewayHarness();
        var page = CheckoutComSamples.Page("Payment Received");
        harness.Handler.Reply(HttpMethod.Get, CheckoutComSamples.PagePath(), HttpStatusCode.OK, page);
        var outage = CheckoutComSamples.Error();
        harness.Handler.Reply(
            HttpMethod.Get,
            CheckoutComSamples.PaymentPath(),
            HttpStatusCode.ServiceUnavailable,
            outage);

        await Assert.ThrowsAsync<CheckoutComApiException>(() => harness.Gateway.RefundAsync(Instruction(), default));

        Assert.Empty(Posts(harness));
    }

    /// <summary>
    /// A failure of the actions look-up is raised and nothing is sent, since a retry could not be ruled out.
    /// </summary>
    [Fact]
    public async Task Refund_ActionsReadFails_ThrowsAndSendsNothing()
    {
        var harness = new GatewayHarness();
        ServePaid(harness);
        harness.Handler.Reply(
            HttpMethod.Get,
            ActionsPath,
            HttpStatusCode.InternalServerError,
            CheckoutComSamples.Error());

        await Assert.ThrowsAsync<CheckoutComApiException>(() => harness.Gateway.RefundAsync(Instruction(), default));

        Assert.Empty(Posts(harness));
    }

    /// <summary>Bad input is refused before any call.</summary>
    [Fact]
    public async Task Refund_BadInput_IsRefusedBeforeAnyCall()
    {
        var harness = new GatewayHarness();
        var blankOrder = new RefundInstruction(" ", 500, RefundId, 0);

        await Assert.ThrowsAsync<ArgumentNullException>(() => harness.Gateway.RefundAsync(null!, default));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => harness.Gateway.RefundAsync(Instruction(amountMinor: 0), default));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => harness.Gateway.RefundAsync(Instruction(amountMinor: -5), default));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => harness.Gateway.RefundAsync(Instruction(alreadyRefundedMinor: -1), default));
        var blankId = Instruction(refundId: " ");
        await Assert.ThrowsAsync<ArgumentException>(() => harness.Gateway.RefundAsync(blankId, default));
        await Assert.ThrowsAsync<ArgumentException>(() => harness.Gateway.RefundAsync(blankOrder, default));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// The overload without a host refund id is the default of the SDK, which refuses it because a retry of it could
    /// refund twice, and nothing is sent.
    /// </summary>
    [Fact]
    public async Task Refund_WithoutAHostId_IsRefused()
    {
        var harness = new GatewayHarness();
        Serve(harness);
        IPaymentPlugin plugin = harness.Gateway;

        await Assert.ThrowsAsync<NotSupportedException>(
            () => plugin.RefundAsync(CheckoutComSamples.PageId, 500, default));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>Neither a key nor an answer body reaches an exception message or a log line.</summary>
    [Fact]
    public async Task Refund_NeverReportsAKeyOrABody()
    {
        var harness = new GatewayHarness();
        ServePaid(harness);
        ServeActions(harness);
        harness.Handler.Reply(
            HttpMethod.Post,
            RefundsPath,
            HttpStatusCode.UnprocessableEntity,
            CheckoutComSamples.Error());

        var ex = await Assert.ThrowsAsync<CheckoutComApiException>(
            () => harness.Gateway.RefundAsync(Instruction(), default));

        Assert.DoesNotContain(GatewayHarness.SandboxKey, ex.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(CheckoutComSamples.LeakMarker, ex.ToString(), StringComparison.Ordinal);
        Assert.All(
            harness.Logger.Entries,
            entry => Assert.DoesNotContain(GatewayHarness.SandboxKey, entry.Message, StringComparison.Ordinal));
    }

    /// <summary>Serves a payment that was authorized and never captured, with the page that names it.</summary>
    /// <param name="harness">The harness.</param>
    /// <param name="paymentStatus">The payment status word.</param>
    /// <param name="actions">The actions of the payment.</param>
    private static void ServeUncaptured(GatewayHarness harness, string paymentStatus, params string[] actions)
    {
        ServePaid(harness, paymentStatus);
        ServeActions(harness, actions);
        var voided = CheckoutComSamples.Void();
        harness.Handler.Reply(HttpMethod.Post, CheckoutComSamples.VoidsPath(), HttpStatusCode.Accepted, voided);
    }

    /// <summary>
    /// The whole of an authorized payment that was never captured is voided under the host's refund id, which is the
    /// idempotency key and the reference of the void, and nothing is refunded.
    /// </summary>
    [Fact]
    public async Task Refund_OfAllOfAnAuthorizedPayment_VoidsItUnderTheHostId()
    {
        var harness = new GatewayHarness();
        ServeUncaptured(harness, "Authorized");

        var reference = await harness.Gateway.RefundAsync(Instruction(amountMinor: 2500), default);

        Assert.Equal("act_synthetic_void", reference);
        var request = Assert.Single(Posts(harness));
        var expectedId = CheckoutComRequestIds.ForRefund(RefundId);
        Assert.Equal(CheckoutComSamples.VoidsPath(), request.Path);
        Assert.Equal(expectedId, request.Headers["Cko-Idempotency-Key"]);
        using var body = JsonDocument.Parse(request.Body);
        Assert.Equal(expectedId, body.RootElement.GetProperty("reference").GetString());
    }

    /// <summary>A part of an authorized payment, or a payment already refunded in part, is not voided.</summary>
    /// <param name="amountMinor">The amount asked.</param>
    /// <param name="alreadyRefundedMinor">What the host recorded as refunded before.</param>
    [Theory]
    [InlineData(500, 0L)]
    [InlineData(2500, 100L)]
    public async Task Refund_OfAPartOfAnAuthorizedPayment_IsRefusedAndSendsNothing(
        long amountMinor, long alreadyRefundedMinor)
    {
        var harness = new GatewayHarness();
        ServeUncaptured(harness, "Authorized");

        var instruction = Instruction(alreadyRefundedMinor: alreadyRefundedMinor, amountMinor: amountMinor);
        var ex = await Assert.ThrowsAsync<CheckoutComRefusalException>(
            () => harness.Gateway.RefundAsync(instruction, default));

        Assert.Equal(CheckoutComRefusalKind.NotPaid, ex.Kind);
        Assert.Empty(Posts(harness));
    }

    /// <summary>A retry after the void reached Checkout.com finds the void by its reference and sends nothing.</summary>
    [Fact]
    public async Task Refund_RetryOfAVoidCheckoutComHolds_AnswersItAndSendsNothing()
    {
        var harness = new GatewayHarness();
        var reference = CheckoutComRequestIds.ForRefund(RefundId);
        ServeUncaptured(harness, "Voided", CheckoutComSamples.Action("act_earlier_void", "Void", reference));

        var id = await harness.Gateway.RefundAsync(Instruction(amountMinor: 2500), default);

        Assert.Equal("act_earlier_void", id);
        Assert.Empty(Posts(harness));
    }

    /// <summary>A void under another reference is not this refund's void: a voided payment stays refused.</summary>
    [Fact]
    public async Task Refund_OfAVoidedPaymentWithoutThisRefundsVoid_IsRefused()
    {
        var harness = new GatewayHarness();
        ServeUncaptured(harness, "Voided", CheckoutComSamples.Action("act_other_void", "Void", "another-reference"));

        var ex = await Assert.ThrowsAsync<CheckoutComRefusalException>(
            () => harness.Gateway.RefundAsync(Instruction(amountMinor: 2500), default));

        Assert.Equal(CheckoutComRefusalKind.NotPaid, ex.Kind);
        Assert.Empty(Posts(harness));
    }

    /// <summary>A void that comes back without an id is never reported as done.</summary>
    [Fact]
    public async Task Refund_VoidWithoutAnId_IsRefused()
    {
        var harness = new GatewayHarness();
        ServePaid(harness, "Authorized");
        ServeActions(harness);
        harness.Handler.Reply(
            HttpMethod.Post, CheckoutComSamples.VoidsPath(), HttpStatusCode.Accepted, CheckoutComSamples.Void(null));

        var ex = await Assert.ThrowsAsync<CheckoutComRefusalException>(
            () => harness.Gateway.RefundAsync(Instruction(amountMinor: 2500), default));

        Assert.Equal(CheckoutComRefusalKind.MissingActionId, ex.Kind);
    }
}
