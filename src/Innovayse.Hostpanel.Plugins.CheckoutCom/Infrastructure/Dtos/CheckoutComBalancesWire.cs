using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Serialization;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Dtos;

/// <summary>The running balances of a payment.</summary>
/// <param name="TotalRefunded">
/// The total refunded so far in minor units; <see langword="null"/> when it is absent or not a whole number.
/// </param>
internal sealed record CheckoutComBalancesWire(
    [property: JsonPropertyName("total_refunded")]
    [property: JsonConverter(typeof(CheckoutComExactIntegerConverter))]
    long? TotalRefunded);
