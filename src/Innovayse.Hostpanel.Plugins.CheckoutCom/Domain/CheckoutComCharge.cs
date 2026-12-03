namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;

/// <summary>The answer to a payment made with a stored card, free of any wire format.</summary>
/// <param name="PaymentId">The id of the payment, or <see langword="null"/> when Checkout.com named none.</param>
/// <param name="Approved">Whether Checkout.com approved the payment.</param>
/// <param name="Status">The payment status word exactly as Checkout.com wrote it, for example <c>Authorized</c>.</param>
/// <param name="RedirectUrl">
/// The address the payer must authenticate at, or <see langword="null"/> when Checkout.com asks for none.
/// </param>
internal sealed record CheckoutComCharge(string? PaymentId, bool Approved, string? Status, string? RedirectUrl);
