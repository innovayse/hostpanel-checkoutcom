using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Serialization;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Dtos;

/// <summary>A hosted payments page as the API returns it (create and show).</summary>
/// <param name="Id">The page id; the gateway order id of this plugin.</param>
/// <param name="Status">The page status word, for example <c>Payment Received</c>.</param>
/// <param name="PaymentId">The id of the payment made on the page.</param>
/// <param name="Links">The links of the page, including the redirect address.</param>
/// <param name="Amount">The amount of the page in minor units; <see langword="null"/> when absent or not whole.</param>
/// <param name="Currency">The alphabetic currency code of the page.</param>
/// <param name="Reference">The reference the page was created with.</param>
internal sealed record CheckoutComPaymentPageWire(
    [property: JsonPropertyName("id")] string? Id,
    [property: JsonPropertyName("status")] string? Status = null,
    [property: JsonPropertyName("payment_id")] string? PaymentId = null,
    [property: JsonPropertyName("_links")] CheckoutComPaymentPageLinksWire? Links = null,
    [property: JsonPropertyName("amount")]
    [property: JsonConverter(typeof(CheckoutComExactIntegerConverter))]
    long? Amount = null,
    [property: JsonPropertyName("currency")] string? Currency = null,
    [property: JsonPropertyName("reference")] string? Reference = null)
{
    /// <summary>Converts the wire page into the plugin's own page.</summary>
    /// <returns>The page.</returns>
    public CheckoutComPaymentPage ToDomain()
    {
        return new CheckoutComPaymentPage(Id, Status, PaymentId, Links?.Redirect?.Href, Amount, Currency, Reference);
    }
}
