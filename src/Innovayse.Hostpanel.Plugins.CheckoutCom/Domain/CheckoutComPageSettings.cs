namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;

/// <summary>The account settings that go into every hosted payments page request beside the payment itself.</summary>
/// <param name="BillingCountry">
/// The ISO 3166-1 alpha-2 country, in capitals, sent as the billing country of a payer the host knows no country for.
/// </param>
/// <param name="ProcessingChannelId">
/// The processing channel the payment is made through, or <see langword="null"/> to name none.
/// </param>
/// <param name="AllowedPaymentMethods">
/// The payment method ids the page may offer, as Checkout.com names them; empty for the methods of the account.
/// </param>
/// <param name="DisabledPaymentMethods">
/// The payment method ids the page must not offer; empty for none.
/// </param>
internal sealed record CheckoutComPageSettings(
    string BillingCountry,
    string? ProcessingChannelId,
    IReadOnlyList<string> AllowedPaymentMethods,
    IReadOnlyList<string> DisabledPaymentMethods);
