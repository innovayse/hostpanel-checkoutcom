namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;

/// <summary>The account settings that go into every hosted payments page request beside the payment itself.</summary>
/// <param name="ProcessingChannelId">The processing channel the payment is made through, or <see langword="null"/> to name none.</param>
/// <param name="BillingCountry">The ISO 3166-1 alpha-2 country sent as the billing country, or <see langword="null"/> to send no billing address.</param>
internal sealed record CheckoutComPageSettings(string? ProcessingChannelId, string? BillingCountry);
