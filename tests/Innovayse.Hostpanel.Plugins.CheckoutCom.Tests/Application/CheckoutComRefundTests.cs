using System.Net;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Tests.Application;

/// <summary>Refunding a payment: safe to repeat, fail closed when a repeat cannot be told from a new refund, and never reported as done when it did not happen.</summary>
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
    /// <param name="refundedJson">The total refunded as a raw JSON token; <see langword="null"/> leaves the balances out.</param>
    private static void ServePaid(GatewayHarness harness, string paymentStatus = "Captured", string? refundedJson = "0")
    {
        harness.Handler.Reply(HttpMethod.Get, CheckoutComSamples.PagePath(), HttpStatusCode.OK, CheckoutComSamples.Page("Payment Received"));
        harness.Handler.Reply(HttpMethod.Get, CheckoutComSamples.PaymentPath(), HttpStatusCode.OK, CheckoutComSamples.Payment(paymentStatus, "2500", "EUR", refundedJson));
    }

    /// <summary>Serves the actions list of the payment.</summary>
    /// <param name="harness">The harness.</param>
    /// <param name="actions">The actions of the payment, each from <see cref="CheckoutComSamples.Action(string, string, string?, bool)"/>.</param>
    private static void ServeActions(GatewayHarness harness, params string[] actions)
    {
        harness.Handler.Reply(HttpMethod.Get, ActionsPath, HttpStatusCode.OK, CheckoutComSamples.Actions(actions));
    }

    /// <summary>Serves the answer of an accepted refund.</summary>
    /// <param name="harness">The harness.</param>
    private static void AcceptRefund(GatewayHarness harness)
    {
        harness.Handler.Reply(HttpMethod.Post, RefundsPath, HttpStatusCode.Accepted, CheckoutComSamples.Refund(ActionId));
    }

    /// <summary>Serves a paid page and payment, the actions list and an accepted refund.</summary>
    /// <param name="harness">The harness.</param>
    /// <param name="paymentStatus">The payment status word.</param>
    /// <param name="refundedJson">The total refunded as a raw JSON token; <see langword="null"/> leaves the balances out.</param>
    /// <param name="actions">The actions of the payment.</param>
    private static void Serve(GatewayHarness harness, string paymentStatus = "Captured", string? refundedJson = "0", params string[] actions)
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
    private static RefundInstruction Instruction(string refundId = RefundId, long alreadyRefundedMinor = 0, long amountMinor = 500)
    {
        return new RefundInstruction(CheckoutComSamples.PageId, amountMinor, refundId, alreadyRefundedMinor);
    }

    /// <summary>The refund is sent to the payment made on the page, with the host id as the idempotency key and as the reference, and its action id is the answer.</summary>
    [Fact]
    public async Task Refund_SendsTheRefundUnderTheHostIdAndReturnsTheActionId()
    {
        var harness = new GatewayHarness();
        Serve(harness);

        var reference = await harness.Gateway.RefundAsync(Instruction(), CancellationToken.None);

        Assert.Equal(ActionId, reference);
        var request = Assert.Single(harness.Handler.Requests, r => r.Method == HttpMethod.Post);
        Assert.Equal(RefundsPath, request.Path);
        Assert.Equal(CheckoutComRequestIds.ForRefund(RefundId), request.Headers["Cko-Idempotency-Key"]);
        using var body = JsonDocument.Parse(request.Body);
        Assert.Equal(500L, body.RootElement.GetProperty("amount").GetInt64());
        Assert.Equal(CheckoutComRequestIds.ForRefund(RefundId), body.RootElement.GetProperty("reference").GetString());
        Assert.Equal("Bearer " + GatewayHarness.SandboxKey, request.Headers["Authorization"]);
    }

    /// <summary>The same host id gives the same key on every call and another id gives another key.</summary>
    [Fact]
    public async Task Refund_KeyFollowsTheHostRefundId()
    {
        var harness = new GatewayHarness();
        Serve(harness);

        await harness.Gateway.RefundAsync(Instruction("refund-1"), CancellationToken.None);
        await harness.Gateway.RefundAsync(Instruction("refund-1"), CancellationToken.None);
        await harness.Gateway.RefundAsync(Instruction("refund-2"), CancellationToken.None);

        var keys = harness.Handler.Requests.Where(r => r.Method == HttpMethod.Post).Select(r => r.Headers["Cko-Idempotency-Key"]).ToArray();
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

        var reference = await harness.Gateway.RefundAsync(Instruction(alreadyRefundedMinor: 300), CancellationToken.None);

        Assert.Equal(ActionId, reference);
    }

    /// <summary>A retry finds the approved refund made under the host id and answers its id without sending a second one.</summary>
    [Fact]
    public async Task Refund_Retry_AnswersTheEarlierRefundAndSendsNothing()
    {
        var harness = new GatewayHarness();
        Serve(harness, "Partially Refunded", "500", CheckoutComSamples.Action("act_earlier", "Refund", CheckoutComRequestIds.ForRefund(RefundId)));

        var reference = await harness.Gateway.RefundAsync(Instruction(), CancellationToken.None);

        Assert.Equal("act_earlier", reference);
        Assert.DoesNotContain(harness.Handler.Requests, r => r.Method == HttpMethod.Post);
    }

    /// <summary>A refund that was not approved, an action of another type and a refund made under another reference are not an earlier refund of this id.</summary>
    [Fact]
    public async Task Refund_ActionsThatAreNotThisRefund_AreIgnored()
    {
        var harness = new GatewayHarness();
        Serve(
            harness,
            "Captured",
            "0",
            CheckoutComSamples.Action("act_declined", "Refund", CheckoutComRequestIds.ForRefund(RefundId), approved: false),
            CheckoutComSamples.Action("act_capture", "Capture", CheckoutComRequestIds.ForRefund(RefundId)),
            CheckoutComSamples.Action("act_other", "Refund", CheckoutComRequestIds.ForRefund("refund-9")),
            CheckoutComSamples.Action("act_none", "Refund", null));

        var reference = await harness.Gateway.RefundAsync(Instruction(), CancellationToken.None);

        Assert.Equal(ActionId, reference);
        Assert.Single(harness.Handler.Requests, r => r.Method == HttpMethod.Post);
    }

    /// <summary>When the total refunded does not read, nothing is sent and the actions are not even asked for.</summary>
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

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => harness.Gateway.RefundAsync(Instruction(), CancellationToken.None));

        Assert.Contains("cannot be read", ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(harness.Handler.Requests, r => r.Method == HttpMethod.Post);
        Assert.DoesNotContain(harness.Handler.Requests, r => r.Path == ActionsPath);
    }

    /// <summary>When the total already covers this refund and no refund carries the host id, a retry cannot be told from a new refund, so nothing is sent.</summary>
    [Fact]
    public async Task Refund_TotalAlreadyCoversTheRefundWithoutAMatchingAction_ThrowsAndSendsNothing()
    {
        var harness = new GatewayHarness();
        Serve(harness, "Partially Refunded", "500");

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => harness.Gateway.RefundAsync(Instruction(), CancellationToken.None));

        Assert.Contains("cannot be told from a new refund", ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(harness.Handler.Requests, r => r.Method == HttpMethod.Post);
    }

    /// <summary>A total that does not yet cover this refund lets it through, the host's record of earlier refunds counted off.</summary>
    [Fact]
    public async Task Refund_TotalThatIsNotYetThisRefund_IsSent()
    {
        var harness = new GatewayHarness();
        Serve(harness, "Partially Refunded", "800");

        var reference = await harness.Gateway.RefundAsync(Instruction(alreadyRefundedMinor: 400, amountMinor: 500), CancellationToken.None);

        Assert.Equal(ActionId, reference);
    }

    /// <summary>A host record as large as a long, against a small total, neither overflows nor blocks the refund.</summary>
    [Fact]
    public async Task Refund_HugeAlreadyRefunded_DoesNotOverflow()
    {
        var harness = new GatewayHarness();
        Serve(harness, "Partially Refunded", "5");

        var reference = await harness.Gateway.RefundAsync(Instruction(alreadyRefundedMinor: long.MaxValue, amountMinor: long.MaxValue), CancellationToken.None);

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
    public async Task Refund_OfAPaymentThatIsNotPaid_ThrowsAndSendsNothing(string status)
    {
        var harness = new GatewayHarness();
        Serve(harness, status);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => harness.Gateway.RefundAsync(Instruction(), CancellationToken.None));

        Assert.Contains("not paid", ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(harness.Handler.Requests, r => r.Method == HttpMethod.Post);
    }

    /// <summary>A page nobody paid, or whose answer is for another page, is never refunded.</summary>
    /// <param name="pageStatus">The page status word.</param>
    /// <param name="paymentId">The payment id the page names, <see langword="null"/> for none.</param>
    /// <param name="pageId">The page id the answer carries.</param>
    [Theory]
    [InlineData("Payment Pending", null, CheckoutComSamples.PageId)]
    [InlineData("Payment Received", null, CheckoutComSamples.PageId)]
    [InlineData("Expired", CheckoutComSamples.PaymentId, CheckoutComSamples.PageId)]
    [InlineData("Payment Received", CheckoutComSamples.PaymentId, "hpp_someone_else")]
    public async Task Refund_OfAPageThatHoldsNoPayment_ThrowsAndSendsNothing(string pageStatus, string? paymentId, string pageId)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, CheckoutComSamples.PagePath(), HttpStatusCode.OK, CheckoutComSamples.Page(pageStatus, paymentId, pageId));

        await Assert.ThrowsAsync<InvalidOperationException>(() => harness.Gateway.RefundAsync(Instruction(), CancellationToken.None));

        Assert.DoesNotContain(harness.Handler.Requests, r => r.Method == HttpMethod.Post);
        Assert.Single(harness.Handler.Requests);
    }

    /// <summary>A payment answer for another payment than the page names is never refunded.</summary>
    [Fact]
    public async Task Refund_AnswerForAnotherPayment_ThrowsAndSendsNothing()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, CheckoutComSamples.PagePath(), HttpStatusCode.OK, CheckoutComSamples.Page("Payment Received"));
        harness.Handler.Reply(HttpMethod.Get, CheckoutComSamples.PaymentPath(), HttpStatusCode.OK, CheckoutComSamples.Payment("Captured", id: "pay_someone_else"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => harness.Gateway.RefundAsync(Instruction(), CancellationToken.None));

        Assert.DoesNotContain(harness.Handler.Requests, r => r.Method == HttpMethod.Post);
    }

    /// <summary>An answer to the refund that names no refund action is a failure, never a refund reported as done.</summary>
    [Fact]
    public async Task Refund_AnswerWithoutAnActionId_IsAFailure()
    {
        var harness = new GatewayHarness();
        ServePaid(harness);
        ServeActions(harness);
        harness.Handler.Reply(HttpMethod.Post, RefundsPath, HttpStatusCode.Accepted, CheckoutComSamples.Refund(null));

        await Assert.ThrowsAsync<CheckoutComApiException>(() => harness.Gateway.RefundAsync(Instruction(), CancellationToken.None));
    }

    /// <summary>A refusal of the refund is raised with its status.</summary>
    [Fact]
    public async Task Refund_RefusedByCheckoutCom_IsRaisedWithTheStatus()
    {
        var harness = new GatewayHarness();
        ServePaid(harness);
        ServeActions(harness);
        harness.Handler.Reply(HttpMethod.Post, RefundsPath, HttpStatusCode.UnprocessableEntity, CheckoutComSamples.Error("refund_amount_exceeds_balance"));

        var ex = await Assert.ThrowsAsync<CheckoutComApiException>(() => harness.Gateway.RefundAsync(Instruction(), CancellationToken.None));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, ex.Status);
        Assert.Equal("refund_amount_exceeds_balance", ex.ErrorType);
    }

    /// <summary>A failure of the payment look-up is raised and nothing is sent.</summary>
    [Fact]
    public async Task Refund_PaymentReadFails_ThrowsAndSendsNothing()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, CheckoutComSamples.PagePath(), HttpStatusCode.OK, CheckoutComSamples.Page("Payment Received"));
        harness.Handler.Reply(HttpMethod.Get, CheckoutComSamples.PaymentPath(), HttpStatusCode.ServiceUnavailable, CheckoutComSamples.Error());

        await Assert.ThrowsAsync<CheckoutComApiException>(() => harness.Gateway.RefundAsync(Instruction(), CancellationToken.None));

        Assert.DoesNotContain(harness.Handler.Requests, r => r.Method == HttpMethod.Post);
    }

    /// <summary>A failure of the actions look-up is raised and nothing is sent, since a retry could not be ruled out.</summary>
    [Fact]
    public async Task Refund_ActionsReadFails_ThrowsAndSendsNothing()
    {
        var harness = new GatewayHarness();
        ServePaid(harness);
        harness.Handler.Reply(HttpMethod.Get, ActionsPath, HttpStatusCode.InternalServerError, CheckoutComSamples.Error());

        await Assert.ThrowsAsync<CheckoutComApiException>(() => harness.Gateway.RefundAsync(Instruction(), CancellationToken.None));

        Assert.DoesNotContain(harness.Handler.Requests, r => r.Method == HttpMethod.Post);
    }

    /// <summary>Bad input is refused before any call.</summary>
    [Fact]
    public async Task Refund_BadInput_IsRefusedBeforeAnyCall()
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentNullException>(() => harness.Gateway.RefundAsync(null!, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => harness.Gateway.RefundAsync(Instruction(amountMinor: 0), CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => harness.Gateway.RefundAsync(Instruction(amountMinor: -5), CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => harness.Gateway.RefundAsync(Instruction(alreadyRefundedMinor: -1), CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>(() => harness.Gateway.RefundAsync(Instruction(refundId: " "), CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>(() => harness.Gateway.RefundAsync(new RefundInstruction(" ", 500, RefundId, 0), CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>The overload without a host id gives every call a new key and does not look at the actions: two refunds of one amount are both legitimate.</summary>
    [Fact]
    public async Task Refund_WithoutAHostId_UsesANewKeyEveryTime()
    {
        var harness = new GatewayHarness();
        Serve(harness);

        await harness.Gateway.RefundAsync(CheckoutComSamples.PageId, 500, CancellationToken.None);
        await harness.Gateway.RefundAsync(CheckoutComSamples.PageId, 500, CancellationToken.None);

        var keys = harness.Handler.Requests.Where(r => r.Method == HttpMethod.Post).Select(r => r.Headers["Cko-Idempotency-Key"]).ToArray();
        Assert.Equal(2, keys.Length);
        Assert.NotEqual(keys[0], keys[1]);
        Assert.DoesNotContain(harness.Handler.Requests, r => r.Path == ActionsPath);
    }

    /// <summary>The overload without a host id refuses an amount that is not above zero.</summary>
    /// <param name="amountMinor">The amount.</param>
    [Theory]
    [InlineData(0L)]
    [InlineData(-1L)]
    public async Task Refund_WithoutAHostId_AmountNotAboveZero_IsRefused(long amountMinor)
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => harness.Gateway.RefundAsync(CheckoutComSamples.PageId, amountMinor, CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>Neither a key nor an answer body reaches an exception message or a log line.</summary>
    [Fact]
    public async Task Refund_NeverReportsAKeyOrABody()
    {
        var harness = new GatewayHarness();
        ServePaid(harness);
        ServeActions(harness);
        harness.Handler.Reply(HttpMethod.Post, RefundsPath, HttpStatusCode.UnprocessableEntity, CheckoutComSamples.Error());

        var ex = await Assert.ThrowsAsync<CheckoutComApiException>(() => harness.Gateway.RefundAsync(Instruction(), CancellationToken.None));

        Assert.DoesNotContain(GatewayHarness.SandboxKey, ex.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("leaky_detail_marker", ex.ToString(), StringComparison.Ordinal);
        Assert.All(harness.Logger.Entries, entry => Assert.DoesNotContain(GatewayHarness.SandboxKey, entry.Message, StringComparison.Ordinal));
    }
}
