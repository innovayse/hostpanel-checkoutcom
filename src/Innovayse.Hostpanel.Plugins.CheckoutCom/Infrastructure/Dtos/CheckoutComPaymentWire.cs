using System.Text.Json;
using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Serialization;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Dtos;

/// <summary>A payment as the Payments API returns it (get payment details).</summary>
/// <param name="Id">The payment id.</param>
/// <param name="Status">The payment status word, for example <c>Captured</c>.</param>
/// <param name="Amount">
/// The payment amount in minor units; <see langword="null"/> when it is absent or not a whole number.
/// </param>
/// <param name="Currency">The alphabetic ISO 4217 currency code, for example <c>EUR</c>.</param>
/// <param name="Balances">The running balances, which carry the total refunded.</param>
/// <param name="Reference">The reference the payment was made with.</param>
/// <param name="Customer">The customer the payment belongs to.</param>
/// <param name="Source">The card the payment was made with.</param>
/// <param name="Metadata">The metadata the payment was made with.</param>
internal sealed record CheckoutComPaymentWire(
    [property: JsonPropertyName("id")] string? Id,
    [property: JsonPropertyName("status")] string? Status = null,
    [property: JsonPropertyName("amount")]
    [property: JsonConverter(typeof(CheckoutComExactIntegerConverter))]
    long? Amount = null,
    [property: JsonPropertyName("currency")] string? Currency = null,
    [property: JsonPropertyName("balances")] CheckoutComBalancesWire? Balances = null,
    [property: JsonPropertyName("reference")] string? Reference = null,
    [property: JsonPropertyName("customer")] CheckoutComPaymentCustomerWire? Customer = null,
    [property: JsonPropertyName("source")] CheckoutComCardWire? Source = null,
    [property: JsonPropertyName("metadata")] JsonElement? Metadata = null)
{
    /// <summary>Converts the wire payment into the plugin's own payment.</summary>
    /// <returns>The payment.</returns>
    public CheckoutComPayment ToDomain()
    {
        return new CheckoutComPayment(
            Id,
            Status,
            Currency,
            Amount,
            Balances?.TotalRefunded,
            Reference,
            Customer?.Id,
            Source?.ToDomain(),
            SaveWasRequested());
    }

    /// <summary>
    /// Tells whether the metadata records that the plugin asked for the card to be stored. A value that is not the
    /// boolean <c>true</c> or the text <c>true</c> is no request, so a card is never read as stored by guesswork.
    /// </summary>
    /// <returns><see langword="true"/> when the metadata carries the request.</returns>
    private bool SaveWasRequested()
    {
        if (Metadata is not { ValueKind: JsonValueKind.Object } metadata
            || !metadata.TryGetProperty(CheckoutComPageMetadataWire.SavePaymentMethodName, out var flag))
        {
            return false;
        }

        return flag.ValueKind == JsonValueKind.True
            || (flag.ValueKind == JsonValueKind.String
                && string.Equals(flag.GetString(), bool.TrueString, StringComparison.OrdinalIgnoreCase));
    }
}
