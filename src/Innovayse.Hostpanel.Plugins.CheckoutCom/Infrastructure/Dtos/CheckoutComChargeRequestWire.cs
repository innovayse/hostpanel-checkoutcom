using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Dtos;

/// <summary>
/// The body of a payment with a stored card, started by the merchant without the payer present (a renewal). The card
/// is captured at once, and it is never authenticated again: a merchant initiated payment is outside 3-D Secure.
/// </summary>
/// <param name="Source">The stored card.</param>
/// <param name="Customer">The customer the card belongs to.</param>
/// <param name="Amount">The amount in minor units.</param>
/// <param name="Currency">The alphabetic currency code.</param>
/// <param name="Reference">The reference of the payment: the idempotency key, so a lookup can find the payment.</param>
/// <param name="Description">The description of the payment, which names the invoice.</param>
/// <param name="ProcessingChannelId">The processing channel, or <see langword="null"/> to send none.</param>
/// <param name="SuccessUrl">The address a payer who must authenticate returns to after paying.</param>
/// <param name="FailureUrl">The address a payer who must authenticate returns to after a failure.</param>
/// <param name="PaymentType">The kind of payment: <c>Unscheduled</c>, a payment not on a fixed schedule.</param>
/// <param name="MerchantInitiated">Always <see langword="true"/>: the payer is not present.</param>
/// <param name="Capture">Always <see langword="true"/>: the money is taken at once.</param>
internal sealed record CheckoutComChargeRequestWire(
    [property: JsonPropertyName("source")] CheckoutComStoredSourceWire Source,
    [property: JsonPropertyName("customer")] CheckoutComCustomerWire Customer,
    [property: JsonPropertyName("amount")] long Amount,
    [property: JsonPropertyName("currency")] string Currency,
    [property: JsonPropertyName("reference")] string Reference,
    [property: JsonPropertyName("description")] string Description,
    [property: JsonPropertyName("processing_channel_id")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? ProcessingChannelId,
    [property: JsonPropertyName("success_url")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? SuccessUrl,
    [property: JsonPropertyName("failure_url")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? FailureUrl,
    [property: JsonPropertyName("payment_type")] string PaymentType = "Unscheduled",
    [property: JsonPropertyName("merchant_initiated")] bool MerchantInitiated = true,
    [property: JsonPropertyName("capture")] bool Capture = true);
