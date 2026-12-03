using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Dtos;

/// <summary>The metadata of a customer: which client of the host it was made for.</summary>
/// <param name="ClientReference">The host's reference of the client.</param>
internal sealed record CheckoutComClientMetadataWire(
    [property: JsonPropertyName(CheckoutComCreateCustomerRequestWire.ClientReferenceName)] string ClientReference);
