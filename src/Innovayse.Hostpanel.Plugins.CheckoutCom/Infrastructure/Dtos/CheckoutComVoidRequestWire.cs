using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Dtos;

/// <summary>The body of a void request.</summary>
/// <param name="Reference">
/// The reference stored on the void action, which a retry looks the void up by.
/// </param>
internal sealed record CheckoutComVoidRequestWire([property: JsonPropertyName("reference")] string Reference);
