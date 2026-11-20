using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Dtos;

/// <summary>The customer details of a payment page request; only the e-mail address is sent.</summary>
/// <param name="Email">The e-mail address of the payer.</param>
internal sealed record CheckoutComCustomerWire([property: JsonPropertyName("email")] string Email);
