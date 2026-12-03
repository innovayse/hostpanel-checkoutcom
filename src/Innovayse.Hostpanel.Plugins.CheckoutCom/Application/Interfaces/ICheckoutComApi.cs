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

    /// <summary>Creates a page that stores a card for a customer without taking money.</summary>
    /// <param name="customerId">The customer the card is stored for.</param>
    /// <param name="reference">The reference of the verification, from <see cref="CheckoutComCardSaves.NewReference"/>.</param>
    /// <param name="returnUrl">The absolute address the payer returns to.</param>
    /// <param name="currency">The currency of the verification.</param>
    /// <param name="settings">The account settings that go into the request.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The created page.</returns>
    Task<CheckoutComPaymentPage> CreateCardSavePageAsync(
        string customerId,
        string reference,
        string returnUrl,
        CheckoutComCurrency currency,
        CheckoutComPageSettings settings,
        CancellationToken ct);

    /// <summary>Creates a customer.</summary>
    /// <param name="email">The e-mail address of the customer.</param>
    /// <param name="name">The name of the customer, or <see langword="null"/> when the host sent none.</param>
    /// <param name="clientReference">The host's reference of the client, kept in the customer's metadata.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The id of the customer, or <see langword="null"/> when Checkout.com named none.</returns>
    Task<string?> CreateCustomerAsync(string email, string? name, string clientReference, CancellationToken ct);

    /// <summary>Reads a customer with the cards stored for it.</summary>
    /// <param name="customerId">The customer id, or the e-mail address of the customer, which Checkout.com also accepts.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The customer, or <see langword="null"/> when Checkout.com does not know it.</returns>
    Task<CheckoutComCustomer?> GetCustomerAsync(string customerId, CancellationToken ct);

    /// <summary>Makes a stored card the default of a customer.</summary>
    /// <param name="customerId">The customer id.</param>
    /// <param name="instrumentId">The card to make the default.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when Checkout.com has taken the change.</returns>
    Task SetDefaultInstrumentAsync(string customerId, string instrumentId, CancellationToken ct);

    /// <summary>Removes a stored card.</summary>
    /// <param name="instrumentId">The card to remove.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the card is removed.</returns>
    Task DeleteInstrumentAsync(string instrumentId, CancellationToken ct);

    /// <summary>Charges a stored card without the payer present.</summary>
    /// <param name="customerId">The customer the card belongs to.</param>
    /// <param name="instrumentId">The stored card.</param>
    /// <param name="amountMinor">The amount in minor units.</param>
    /// <param name="currency">The currency of the amount.</param>
    /// <param name="idempotencyKey">
    /// The key of this attempt: sent as the idempotency key, so a repeat returns the first answer instead of charging
    /// again, and stored as the reference of the payment, so a later look can find it.
    /// </param>
    /// <param name="description">The description of the payment, which names the invoice.</param>
    /// <param name="returnUrl">The address a payer who must authenticate returns to, or <see langword="null"/>.</param>
    /// <param name="processingChannelId">The processing channel, or <see langword="null"/> to send none.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The answer to the payment.</returns>
    Task<CheckoutComCharge> CreateChargeAsync(
        string customerId,
        string instrumentId,
        long amountMinor,
        CheckoutComCurrency currency,
        string idempotencyKey,
        string description,
        string? returnUrl,
        string? processingChannelId,
        CancellationToken ct);

    /// <summary>Lists the payments made with a reference.</summary>
    /// <param name="reference">The reference.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The payments, in the order Checkout.com lists them.</returns>
    Task<IReadOnlyList<CheckoutComPayment>> FindPaymentsByReferenceAsync(string reference, CancellationToken ct);

    /// <summary>Lists the disputes of a payment.</summary>
    /// <param name="paymentId">The payment id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The disputes; empty when there are none.</returns>
    Task<IReadOnlyList<CheckoutComDispute>> ListDisputesAsync(string paymentId, CancellationToken ct);
}
