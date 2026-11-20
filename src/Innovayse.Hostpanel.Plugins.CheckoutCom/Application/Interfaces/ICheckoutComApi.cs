using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Application.Interfaces;

/// <summary>
/// The calls this plugin makes to Checkout.com. The application layer depends on this port, never on the HTTP client
/// that implements it, so the layer can be tested without a network.
/// </summary>
internal interface ICheckoutComApi
{
    /// <summary>
    /// Creates a hosted payments page. Checkout.com answers with the page id and the address to send the payer to.
    /// </summary>
    /// <param name="instruction">The payment to start.</param>
    /// <param name="currency">The currency to charge in.</param>
    /// <param name="settings">The account settings that go into the request.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The created page.</returns>
    Task<CheckoutComPaymentPage> CreatePaymentPageAsync(
        PaymentInstruction instruction,
        CheckoutComCurrency currency,
        CheckoutComPageSettings settings,
        CancellationToken ct);

    /// <summary>Reads a hosted payments page.</summary>
    /// <param name="pageId">The page id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The page, or <see langword="null"/> when Checkout.com does not know a page with that id.</returns>
    Task<CheckoutComPaymentPage?> GetPaymentPageAsync(string pageId, CancellationToken ct);

    /// <summary>Reads a payment.</summary>
    /// <param name="paymentId">The payment id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The payment.</returns>
    Task<CheckoutComPayment> GetPaymentAsync(string paymentId, CancellationToken ct);

    /// <summary>Lists the actions of a payment.</summary>
    /// <param name="paymentId">The payment id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The actions, in the order Checkout.com lists them.</returns>
    Task<IReadOnlyList<CheckoutComAction>> ListActionsAsync(string paymentId, CancellationToken ct);

    /// <summary>Refunds a captured payment, fully or partly.</summary>
    /// <param name="paymentId">The payment id.</param>
    /// <param name="amountMinor">The amount to refund, in minor units.</param>
    /// <param name="requestId">
    /// The id of this refund: sent as the idempotency key, so the same id returns the first answer instead of refunding
    /// again, and stored as the refund's reference, so a later look can find the refund.
    /// </param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The refund.</returns>
    Task<CheckoutComRefund> CreateRefundAsync(
        string paymentId,
        long amountMinor,
        string requestId,
        CancellationToken ct);

    /// <summary>Voids an authorized payment that was not captured, which gives all of it back.</summary>
    /// <param name="paymentId">The payment id.</param>
    /// <param name="requestId">
    /// The id of this void: sent as the idempotency key, so the same id returns the first answer instead of voiding
    /// again, and stored as the void's reference, so a later look can find the void.
    /// </param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The void.</returns>
    Task<CheckoutComVoid> CreateVoidAsync(string paymentId, string requestId, CancellationToken ct);
}
