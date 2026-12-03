namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;

/// <summary>A card Checkout.com keeps for a customer, as the plugin understands it, free of any wire format.</summary>
/// <param name="Id">The instrument id, which a stored payment names as its source (<c>src_</c> followed by letters and digits).</param>
/// <param name="Scheme">The card scheme in Checkout.com's words, for example <c>Visa</c>, or <see langword="null"/>.</param>
/// <param name="Last4">The last four digits of the card number, or <see langword="null"/> when none is named.</param>
/// <param name="ExpiryMonth">The expiry month from 1 to 12, or 0 when Checkout.com names none.</param>
/// <param name="ExpiryYear">The four digit expiry year, or 0 when Checkout.com names none.</param>
internal sealed record CheckoutComInstrument(
    string Id,
    string? Scheme,
    string? Last4,
    int ExpiryMonth,
    int ExpiryYear);
