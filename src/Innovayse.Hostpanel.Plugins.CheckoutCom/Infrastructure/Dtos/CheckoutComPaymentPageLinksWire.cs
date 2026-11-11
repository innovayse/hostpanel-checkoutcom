using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Dtos;

/// <summary>The links of a hosted payments page.</summary>
/// <param name="Redirect">The page the payer is sent to.</param>
internal sealed record CheckoutComPaymentPageLinksWire(
    [property: JsonPropertyName("redirect")] CheckoutComLinkWire? Redirect);
