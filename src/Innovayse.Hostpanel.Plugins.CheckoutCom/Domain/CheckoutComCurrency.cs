namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;

/// <summary>One currency the plugin charges in.</summary>
/// <param name="Alpha">The alphabetic ISO 4217 code Checkout.com uses, for example <c>EUR</c>.</param>
/// <param name="Numeric">The ISO 4217 numeric code the host uses, for example <c>978</c>.</param>
internal sealed record CheckoutComCurrency(string Alpha, string Numeric);
