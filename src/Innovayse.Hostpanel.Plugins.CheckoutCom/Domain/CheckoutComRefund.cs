namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;

/// <summary>The answer to a refund request, free of any wire format.</summary>
/// <param name="ActionId">The id of the refund action, or <see langword="null"/> when Checkout.com named none.</param>
internal sealed record CheckoutComRefund(string? ActionId);
