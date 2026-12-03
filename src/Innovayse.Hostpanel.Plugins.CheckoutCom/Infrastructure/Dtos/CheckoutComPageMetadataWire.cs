using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Dtos;

/// <summary>The free-form metadata of a payment page request.</summary>
/// <param name="OrderNumber">The host's order number.</param>
/// <param name="SavePaymentMethod">
/// <see langword="true"/> when the page asks Checkout.com to store the payer's card; <see langword="null"/> leaves the
/// member out. It comes back on the payment, which is how a read of the payment knows the card was meant to be stored.
/// </param>
internal sealed record CheckoutComPageMetadataWire(
    [property: JsonPropertyName("orderNumber")] string OrderNumber,
    [property: JsonPropertyName("savePaymentMethod")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    bool? SavePaymentMethod = null)
{
    /// <summary>The name of the metadata member that records the request to store the card.</summary>
    public const string SavePaymentMethodName = "savePaymentMethod";
}
