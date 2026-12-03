namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;

/// <summary>A dispute (charge-back) on a payment, as the plugin understands it.</summary>
/// <param name="Id">The dispute id.</param>
/// <param name="Status">The dispute status word exactly as Checkout.com wrote it, for example <c>lost</c>.</param>
/// <param name="PaymentId">The id of the payment the dispute is on, or <see langword="null"/> when none is named.</param>
internal sealed record CheckoutComDispute(string? Id, string? Status, string? PaymentId);
