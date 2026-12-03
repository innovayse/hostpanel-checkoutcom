using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Dtos;

/// <summary>The answer of the disputes list.</summary>
/// <param name="Data">The disputes found.</param>
internal sealed record CheckoutComDisputeListWire(
    [property: JsonPropertyName("data")] List<CheckoutComDisputeWire?>? Data);
