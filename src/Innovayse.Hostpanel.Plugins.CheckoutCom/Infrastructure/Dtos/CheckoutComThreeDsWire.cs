using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Dtos;

/// <summary>The <c>3ds</c> member of a request: 3-D Secure authentication of the payer.</summary>
/// <param name="Enabled">Whether the payment is authenticated with 3-D Secure.</param>
internal sealed record CheckoutComThreeDsWire([property: JsonPropertyName("enabled")] bool Enabled);
