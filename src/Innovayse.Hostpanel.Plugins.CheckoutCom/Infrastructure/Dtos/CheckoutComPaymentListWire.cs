using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Dtos;

/// <summary>The answer of the payments list, which the plugin asks for by reference.</summary>
/// <param name="Data">The payments found.</param>
internal sealed record CheckoutComPaymentListWire(
    [property: JsonPropertyName("data")] List<CheckoutComPaymentWire?>? Data);
