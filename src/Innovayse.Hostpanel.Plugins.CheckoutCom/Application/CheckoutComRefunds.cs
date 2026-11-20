using Innovayse.Hostpanel.Plugins.CheckoutCom.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain.Exceptions;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Application;

/// <summary>
/// Refunds the payment made on a hosted payments page, safe to repeat. It sends nothing unless the page and the payment
/// are the ones asked for, the payment was paid, and the total refunded can be read; a retry is answered from the
/// refund already made, and a retry that cannot be told from a new refund is refused. A payment that was authorized
/// and not captured has nothing to refund, so the whole of it is voided instead, and a retry is answered from the void
/// already made. A page that Checkout.com does not
/// know under the key of the mode but knows under the other mode's key is refused as a mode mismatch, which tells the
/// administrator what to fix.
/// </summary>
internal sealed class CheckoutComRefunds
{
    /// <summary>The reason given when the payment answer is not for the payment asked for.</summary>
    private const string NotThePayment = "the answer is not for the payment that was asked for";

    /// <summary>The reason given when the page answer is not for the page asked for.</summary>
    private const string NotThePage = "the answer is not for the payment page that was asked for";

    /// <summary>The reason given when Checkout.com does not know the page.</summary>
    private const string UnknownPage = "the payment page is not known to Checkout.com, so it cannot be refunded";

    /// <summary>The reason given when no payment was made on the page.</summary>
    private const string NoPayment = "no payment was made on the page, so it cannot be refunded";

    /// <summary>The reason given when the payment was not paid.</summary>
    private const string NotPaid = "the payment is not paid, so it cannot be refunded";

    /// <summary>The reason given when the total refunded cannot be read.</summary>
    private const string TotalUnreadable =
        "the total refunded of the payment cannot be read, so the refund was not sent";

    /// <summary>The reason given when a retry cannot be told from a new refund.</summary>
    private const string RetryAmbiguous =
        "the payment is already refunded by this amount and no refund carries this id, " +
        "so a retry cannot be told from a new refund";

    /// <summary>The reason given when the refund came back without an id.</summary>
    private const string NoActionId = "the refund came back without a refund id";

    /// <summary>The client to ask with.</summary>
    private readonly ICheckoutComApi _client;

    /// <summary>Tells a page that never existed from one made in the other environment.</summary>
    private readonly CheckoutComModeCheck _modeCheck;

    /// <summary>Logger for the warning written when a refund comes back without an id.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes the refunds.</summary>
    /// <param name="client">The client to ask with.</param>
    /// <param name="modeCheck">Tells a page that never existed from one made in the other environment.</param>
    /// <param name="logger">Logger for the warning written when a refund comes back without an id.</param>
    public CheckoutComRefunds(ICheckoutComApi client, CheckoutComModeCheck modeCheck, ILogger logger)
    {
        _client = client;
        _modeCheck = modeCheck;
        _logger = logger;
    }

    /// <summary>Refunds the payment made on a hosted payments page.</summary>
    /// <param name="gatewayOrderId">The payment page id.</param>
    /// <param name="amountMinor">The amount in minor units; above zero.</param>
    /// <param name="requestId">
    /// The id of the refund: the idempotency key and the reference of the refund action, or of the void action.
    /// </param>
    /// <param name="alreadyRefundedMinor">What the host has recorded as refunded before this refund.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The id of the refund action, or of the void action for a payment that was never captured; the same one on a
    /// repeat under the same request id.
    /// </returns>
    /// <exception cref="CheckoutComRefusalException">
    /// The page is unknown or made in the other mode, the answer is for another page or payment, the payment is not
    /// paid, the total refunded cannot be read, a retry cannot be told from a new refund, or the refund came back
    /// without an id.
    /// </exception>
    public async Task<string> RefundAsync(
        string gatewayOrderId,
        long amountMinor,
        string requestId,
        long alreadyRefundedMinor,
        CancellationToken ct)
    {
        var page = await _client.GetPaymentPageAsync(gatewayOrderId, ct);
        if (page is null)
        {
            await _modeCheck.ThrowWhenPageIsInOtherModeAsync(gatewayOrderId, ct);
            throw Refuse(CheckoutComRefusalKind.PageUnknown, UnknownPage);
        }

        var paymentId = SettledPaymentId(page, gatewayOrderId);
        var payment = await _client.GetPaymentAsync(paymentId, ct);
        if (!payment.IsFor(paymentId))
        {
            throw Refuse(CheckoutComRefusalKind.AnswerForAnotherResource, NotThePayment);
        }

        var status = CheckoutComStatusWords.Parse(payment.Status, CheckoutComPaymentStatus.Unknown);
        if (!CheckoutComPaymentStates.IsPaid(status))
        {
            var undone = await UndoUncapturedAsync(
                payment, paymentId, status, requestId, amountMinor, alreadyRefundedMinor, ct);
            return undone ?? throw Refuse(CheckoutComRefusalKind.NotPaid, NotPaid);
        }

        var earlier = await FindEarlierRefundAsync(
            payment,
            paymentId,
            requestId,
            alreadyRefundedMinor,
            amountMinor,
            ct);
        if (earlier is not null)
        {
            return earlier;
        }

        var refund = await _client.CreateRefundAsync(paymentId, amountMinor, requestId, ct);
        if (string.IsNullOrEmpty(refund.ActionId))
        {
            _logger.LogWarning("Checkout.com refund of payment {PaymentId} came back without a refund id", paymentId);
            throw Refuse(CheckoutComRefusalKind.MissingActionId, NoActionId);
        }

        return refund.ActionId;
    }

    /// <summary>Builds the refusal of a refund with a fixed sentence.</summary>
    /// <param name="kind">Why the refund is refused.</param>
    /// <param name="reason">The reason, as a short clause with no data in it.</param>
    /// <returns>The exception to throw.</returns>
    private static CheckoutComRefusalException Refuse(CheckoutComRefusalKind kind, string reason)
    {
        return new CheckoutComRefusalException(kind, $"Checkout.com: {reason}.");
    }

    /// <summary>Finds the payment made on a page that is to be refunded.</summary>
    /// <param name="page">The page as Checkout.com reports it.</param>
    /// <param name="requestedId">The page id the host asked about.</param>
    /// <returns>The id of the payment made on the page.</returns>
    /// <exception cref="CheckoutComRefusalException">
    /// The answer is for another page, or no payment was made on the page.
    /// </exception>
    private static string SettledPaymentId(CheckoutComPaymentPage page, string requestedId)
    {
        if (!page.IsFor(requestedId))
        {
            throw Refuse(CheckoutComRefusalKind.AnswerForAnotherResource, NotThePage);
        }

        var status = CheckoutComStatusWords.Parse(page.Status, CheckoutComPageStatus.Unknown);
        if (status != CheckoutComPageStatus.PaymentReceived || string.IsNullOrEmpty(page.PaymentId))
        {
            throw Refuse(CheckoutComRefusalKind.NoPaymentOnPage, NoPayment);
        }

        return page.PaymentId;
    }

    /// <summary>
    /// Looks for a refund already made under a request id, which is the answer of a retry. The total refunded must be
    /// readable first: without it a retry cannot be told from a new refund, so nothing is sent.
    /// </summary>
    /// <param name="payment">The payment as Checkout.com reports it.</param>
    /// <param name="paymentId">The payment id.</param>
    /// <param name="requestId">The id of the refund.</param>
    /// <param name="alreadyRefundedMinor">What the host recorded as refunded before this refund.</param>
    /// <param name="amountMinor">The amount of this refund.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The id of the earlier refund, or <see langword="null"/> when none was made and the refund may be sent.
    /// </returns>
    /// <exception cref="CheckoutComRefusalException">
    /// The total refunded cannot be read, or it already covers this refund and no earlier refund carries the id.
    /// </exception>
    private async Task<string?> FindEarlierRefundAsync(
        CheckoutComPayment payment,
        string paymentId,
        string requestId,
        long alreadyRefundedMinor,
        long amountMinor,
        CancellationToken ct)
    {
        if (payment.RefundedMinor is null or < 0)
        {
            throw Refuse(CheckoutComRefusalKind.RefundedTotalUnreadable, TotalUnreadable);
        }

        var actions = await _client.ListActionsAsync(paymentId, ct);
        var earlier = EarlierAction(actions, requestId, CheckoutComActionType.Refund);
        if (earlier is not null)
        {
            return earlier;
        }

        // Failing closed: the total says this refund, or one of the same size, was made, and refunding again could pay
        // the payer twice. The difference cannot overflow: both numbers are at least zero.
        if (payment.RefundedMinor.Value - alreadyRefundedMinor >= amountMinor)
        {
            throw Refuse(CheckoutComRefusalKind.RetryAmbiguous, RetryAmbiguous);
        }

        return null;
    }

    /// <summary>
    /// Undoes a payment that was never captured. A payment that is still authorized has taken no money, so there is
    /// nothing to refund: the whole of it is voided. A payment that is already voided is a retry, answered from the
    /// void that was made under the request id. Anything else is not undone here.
    /// </summary>
    /// <param name="payment">The payment as Checkout.com reports it.</param>
    /// <param name="paymentId">The payment id.</param>
    /// <param name="status">The parsed status of the payment.</param>
    /// <param name="requestId">The id of the refund, which is the reference of the void.</param>
    /// <param name="amountMinor">The amount asked to be refunded.</param>
    /// <param name="alreadyRefundedMinor">What the host recorded as refunded before this refund.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The id of the void action, or <see langword="null"/> when the payment is not one that is voided: a void takes
    /// the whole authorization, so a part of it, or a payment in any other state, is left to the caller to refuse.
    /// </returns>
    /// <exception cref="CheckoutComRefusalException">The void came back without an id.</exception>
    private async Task<string?> UndoUncapturedAsync(
        CheckoutComPayment payment,
        string paymentId,
        CheckoutComPaymentStatus status,
        string requestId,
        long amountMinor,
        long alreadyRefundedMinor,
        CancellationToken ct)
    {
        if (status == CheckoutComPaymentStatus.Voided)
        {
            var actions = await _client.ListActionsAsync(paymentId, ct);
            return EarlierAction(actions, requestId, CheckoutComActionType.Void);
        }

        if (status != CheckoutComPaymentStatus.Authorized
            || alreadyRefundedMinor != 0
            || payment.AmountMinor != amountMinor)
        {
            return null;
        }

        var voided = await _client.CreateVoidAsync(paymentId, requestId, ct);
        if (string.IsNullOrEmpty(voided.ActionId))
        {
            _logger.LogWarning("Checkout.com void of payment {PaymentId} came back without a void id", paymentId);
            throw Refuse(CheckoutComRefusalKind.MissingActionId, NoActionId);
        }

        return voided.ActionId;
    }

    /// <summary>Finds the id of an approved action of a type that was made under a request id.</summary>
    /// <param name="actions">The actions of the payment.</param>
    /// <param name="requestId">The id of the refund, which is the reference of the action.</param>
    /// <param name="type">The type of action wanted.</param>
    /// <returns>The id of the action, or <see langword="null"/> when none matches.</returns>
    private static string? EarlierAction(
        IReadOnlyList<CheckoutComAction> actions, string requestId, CheckoutComActionType type)
    {
        return actions.FirstOrDefault(a => a.Approved
            && a.Reference == requestId
            && CheckoutComStatusWords.Parse(a.Type, CheckoutComActionType.Unknown) == type
            && !string.IsNullOrEmpty(a.Id))?.Id;
    }
}
