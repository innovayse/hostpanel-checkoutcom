using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Dtos;

/// <summary>A hosted payments page as the API returns it (create and show).</summary>
/// <param name="Id">The page id; the gateway order id of this plugin.</param>
/// <param name="Status">The page status word, for example <c>Payment Received</c>.</param>
/// <param name="PaymentId">The id of the payment made on the page.</param>
/// <param name="Links">The links of the page, including the redirect address.</param>
internal sealed record CheckoutComPaymentPageWire(
    [property: JsonPropertyName("id")] string? Id,
    [property: JsonPropertyName("status")] string? Status = null,
    [property: JsonPropertyName("payment_id")] string? PaymentId = null,
    [property: JsonPropertyName("_links")] CheckoutComPaymentPageLinksWire? Links = null)
{
    /// <summary>Converts the wire page into the plugin's own page.</summary>
    /// <returns>The page.</returns>
    public CheckoutComPaymentPage ToDomain()
    {
        return new CheckoutComPaymentPage(Id, Status, PaymentId, Links?.Redirect?.Href);
    }
}
