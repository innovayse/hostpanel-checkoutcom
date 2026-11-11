using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Dtos;

/// <summary>The free-form metadata of a payment page request.</summary>
/// <param name="OrderNumber">The host's order number.</param>
internal sealed record CheckoutComPageMetadataWire([property: JsonPropertyName("orderNumber")] string OrderNumber);
