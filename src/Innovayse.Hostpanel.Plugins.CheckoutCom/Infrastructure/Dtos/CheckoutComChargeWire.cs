using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Dtos;

/// <summary>The answer to a payment request.</summary>
/// <param name="Id">The payment id.</param>
/// <param name="Approved">Whether the payment was approved.</param>
/// <param name="Status">The payment status word.</param>
/// <param name="Links">The links, including the address a payer authenticates at.</param>
internal sealed record CheckoutComChargeWire(
    [property: JsonPropertyName("id")] string? Id,
    [property: JsonPropertyName("approved")] bool? Approved = null,
    [property: JsonPropertyName("status")] string? Status = null,
    [property: JsonPropertyName("_links")] CheckoutComPaymentPageLinksWire? Links = null)
{
    /// <summary>Converts the wire answer into the plugin's own charge.</summary>
    /// <returns>The charge.</returns>
    public CheckoutComCharge ToDomain()
    {
        return new CheckoutComCharge(Id, Approved == true, Status, Links?.Redirect?.Href);
    }
}
