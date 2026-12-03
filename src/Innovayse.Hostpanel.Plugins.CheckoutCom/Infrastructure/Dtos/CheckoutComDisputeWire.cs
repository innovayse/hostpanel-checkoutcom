using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Dtos;

/// <summary>One dispute as the Disputes API lists it.</summary>
/// <param name="Id">The dispute id.</param>
/// <param name="Status">The dispute status word, for example <c>lost</c>.</param>
/// <param name="PaymentId">The id of the payment the dispute is on.</param>
internal sealed record CheckoutComDisputeWire(
    [property: JsonPropertyName("id")] string? Id,
    [property: JsonPropertyName("status")] string? Status = null,
    [property: JsonPropertyName("payment_id")] string? PaymentId = null)
{
    /// <summary>Converts the wire dispute into the plugin's own dispute.</summary>
    /// <returns>The dispute.</returns>
    public CheckoutComDispute ToDomain()
    {
        return new CheckoutComDispute(Id, Status, PaymentId);
    }
}
