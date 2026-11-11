using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Dtos;

/// <summary>The body of a refund request.</summary>
/// <param name="Amount">The amount to refund, in minor units.</param>
/// <param name="Reference">
/// The reference stored on the refund action, which a retry looks the refund up by.
/// </param>
internal sealed record CheckoutComRefundRequestWire(
    [property: JsonPropertyName("amount")] long Amount,
    [property: JsonPropertyName("reference")] string Reference);
