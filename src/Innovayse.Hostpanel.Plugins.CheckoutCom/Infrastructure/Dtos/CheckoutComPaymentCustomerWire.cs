using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Dtos;

/// <summary>The customer of a payment as the Payments API returns it.</summary>
/// <param name="Id">The customer id.</param>
internal sealed record CheckoutComPaymentCustomerWire([property: JsonPropertyName("id")] string? Id);
