using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Dtos;

/// <summary>The body that makes an instrument the default of a customer.</summary>
/// <param name="Default">The id of the instrument.</param>
internal sealed record CheckoutComDefaultInstrumentRequestWire([property: JsonPropertyName("default")] string Default);
