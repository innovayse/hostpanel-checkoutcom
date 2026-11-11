using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Dtos;

/// <summary>The billing address of a payment page request; only the country is sent.</summary>
/// <param name="Country">The ISO 3166-1 alpha-2 country, in capitals.</param>
internal sealed record CheckoutComBillingAddressWire([property: JsonPropertyName("country")] string Country);
