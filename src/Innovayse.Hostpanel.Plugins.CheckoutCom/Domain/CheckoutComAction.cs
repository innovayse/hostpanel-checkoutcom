namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;

/// <summary>One action on a payment (an authorization, a capture, a refund), as the plugin understands it.</summary>
/// <param name="Id">The action id; the reference this plugin hands back to the host for a refund.</param>
/// <param name="Type">The action type word exactly as Checkout.com wrote it, for example <c>Refund</c>.</param>
/// <param name="Reference">The reference the action was made under, or <see langword="null"/> when it has none.</param>
/// <param name="Approved">Whether Checkout.com approved the action.</param>
internal sealed record CheckoutComAction(string? Id, string? Type, string? Reference, bool Approved);
