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
internal sealed record CheckoutComPaymentWire(
    [property: JsonPropertyName("id")] string? Id,
    [property: JsonPropertyName("status")] string? Status = null,
    [property: JsonPropertyName("amount")]
    [property: JsonConverter(typeof(CheckoutComExactIntegerConverter))]
    long? Amount = null,
    [property: JsonPropertyName("currency")] string? Currency = null,
    [property: JsonPropertyName("balances")] CheckoutComBalancesWire? Balances = null)
{
    /// <summary>Converts the wire payment into the plugin's own payment.</summary>
    /// <returns>The payment.</returns>
    public CheckoutComPayment ToDomain()
    {
        return new CheckoutComPayment(Id, Status, Currency, Amount, Balances?.TotalRefunded);
    }
}
