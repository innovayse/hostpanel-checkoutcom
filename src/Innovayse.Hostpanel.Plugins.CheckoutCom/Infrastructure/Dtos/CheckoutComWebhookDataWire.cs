using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Dtos;

/// <summary>The part of the <c>data</c> member of a Checkout.com event that the plugin reads.</summary>
/// <param name="Reference">The reference of the payment, which is the order number of the page.</param>
/// <param name="PaymentReference">
/// The reference of the payment a dispute event is about, which is the order number of the page.
/// </param>
internal sealed record CheckoutComWebhookDataWire(
    [property: JsonPropertyName("reference")] string? Reference,
    [property: JsonPropertyName("payment_reference")] string? PaymentReference = null);
