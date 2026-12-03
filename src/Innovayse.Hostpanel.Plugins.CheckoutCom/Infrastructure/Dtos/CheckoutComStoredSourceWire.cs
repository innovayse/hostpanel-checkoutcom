using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Dtos;

/// <summary>The <c>source</c> of a payment made with a card Checkout.com stores.</summary>
/// <param name="Id">The instrument id.</param>
/// <param name="Type">The kind of source: <c>id</c>, a stored instrument.</param>
internal sealed record CheckoutComStoredSourceWire(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("type")] string Type = "id");
