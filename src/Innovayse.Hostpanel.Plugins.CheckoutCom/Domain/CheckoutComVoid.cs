namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;

/// <summary>The answer to a void request, free of any wire format.</summary>
/// <param name="ActionId">The id of the void action, or <see langword="null"/> when Checkout.com named none.</param>
internal sealed record CheckoutComVoid(string? ActionId);
