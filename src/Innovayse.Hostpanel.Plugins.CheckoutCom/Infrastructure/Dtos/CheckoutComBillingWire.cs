using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Dtos;

/// <summary>The billing details of a payment page request.</summary>
/// <param name="Address">The billing address.</param>
internal sealed record CheckoutComBillingWire(
    [property: JsonPropertyName("address")] CheckoutComBillingAddressWire Address);
