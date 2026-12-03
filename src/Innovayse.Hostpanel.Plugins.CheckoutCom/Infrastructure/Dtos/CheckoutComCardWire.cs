using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Serialization;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Dtos;

/// <summary>
/// A card as Checkout.com returns it, as the source of a payment or as an instrument of a customer. The two shapes
/// share their member names.
/// </summary>
/// <param name="Id">The instrument id.</param>
/// <param name="Type">The kind of source or instrument, for example <c>card</c>.</param>
/// <param name="Scheme">The card scheme, for example <c>Visa</c>.</param>
/// <param name="Last4">The last four digits of the card number.</param>
/// <param name="ExpiryMonth">The expiry month; <see langword="null"/> when absent or not a whole number.</param>
/// <param name="ExpiryYear">The four digit expiry year; <see langword="null"/> when absent or not a whole number.</param>
internal sealed record CheckoutComCardWire(
    [property: JsonPropertyName("id")] string? Id,
    [property: JsonPropertyName("type")] string? Type = null,
    [property: JsonPropertyName("scheme")] string? Scheme = null,
    [property: JsonPropertyName("last4")] string? Last4 = null,
    [property: JsonPropertyName("expiry_month")]
    [property: JsonConverter(typeof(CheckoutComExactIntegerConverter))]
    long? ExpiryMonth = null,
    [property: JsonPropertyName("expiry_year")]
    [property: JsonConverter(typeof(CheckoutComExactIntegerConverter))]
    long? ExpiryYear = null)
{
    /// <summary>The kind of source and instrument that is a card.</summary>
    private const string CardType = "card";

    /// <summary>Converts the wire card into the plugin's own instrument.</summary>
    /// <returns>
    /// The instrument, or <see langword="null"/> when this is not a card or names no id, so a bank account or a wallet
    /// is never offered as a card.
    /// </returns>
    public CheckoutComInstrument? ToDomain()
    {
        if (string.IsNullOrWhiteSpace(Id) || !string.Equals(Type, CardType, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return new CheckoutComInstrument(
            Id,
            Scheme,
            Last4,
            ExpiryMonth is >= 1 and <= 12 ? (int)ExpiryMonth.Value : 0,
            ExpiryYear is >= 1000 and <= 9999 ? (int)ExpiryYear.Value : 0);
    }
}
