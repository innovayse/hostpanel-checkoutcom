using System.Text.Json.Serialization;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Dtos;

/// <summary>
/// The body that creates one hosted payments page. The payer is returned to the host's URL whatever the outcome (the
/// host reads the outcome from the status, not from the URL), and the amount is the host's whole number of minor units,
/// sent as it is and never rounded.
/// </summary>
/// <param name="Amount">The amount in minor units.</param>
/// <param name="Currency">The alphabetic currency code.</param>
/// <param name="Reference">The host's order number.</param>
/// <param name="Description">The description shown to the payer.</param>
/// <param name="SuccessUrl">The address the payer returns to after paying.</param>
/// <param name="CancelUrl">The address the payer returns to after cancelling.</param>
/// <param name="FailureUrl">The address the payer returns to after a failure.</param>
/// <param name="Metadata">The free-form metadata of the page.</param>
/// <param name="Billing">The billing details of the page.</param>
/// <param name="ProcessingChannelId">The processing channel, or <see langword="null"/> to send none.</param>
/// <param name="Locale">The locale of the page, or <see langword="null"/> to keep its default.</param>
/// <param name="Capture">
/// <see langword="true"/>: the payment is captured as soon as it is authorized, whatever the account default, so an
/// authorized payment never waits for a capture nobody makes.
/// </param>
/// <param name="Customer">The payer's details, or <see langword="null"/> when the host knows no e-mail address.</param>
/// <param name="AllowPaymentMethods">
/// The payment methods the page may offer, or <see langword="null"/> when none are named.
/// </param>
/// <param name="DisabledPaymentMethods">The payment methods the page must not offer, or <see langword="null"/>.</param>
internal sealed record CheckoutComPaymentPageRequestWire(
    [property: JsonPropertyName("amount")] long Amount,
    [property: JsonPropertyName("currency")] string Currency,
    [property: JsonPropertyName("reference")] string Reference,
    [property: JsonPropertyName("description")] string Description,
    [property: JsonPropertyName("success_url")] string SuccessUrl,
    [property: JsonPropertyName("cancel_url")] string CancelUrl,
    [property: JsonPropertyName("failure_url")] string FailureUrl,
    [property: JsonPropertyName("metadata")] CheckoutComPageMetadataWire Metadata,
    [property: JsonPropertyName("billing")] CheckoutComBillingWire Billing,
    [property: JsonPropertyName("processing_channel_id")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? ProcessingChannelId,
    [property: JsonPropertyName("locale")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? Locale,
    [property: JsonPropertyName("capture")] bool Capture,
    [property: JsonPropertyName("customer")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    CheckoutComCustomerWire? Customer,
    [property: JsonPropertyName("allow_payment_methods")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<string>? AllowPaymentMethods,
    [property: JsonPropertyName("disabled_payment_methods")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<string>? DisabledPaymentMethods)
{
    /// <summary>
    /// Builds the request of a payment from the host's instruction and the account settings. The billing country is the
    /// client's own when the host knows a valid one, and the fallback of the settings otherwise.
    /// </summary>
    /// <param name="instruction">The host's payment instruction.</param>
    /// <param name="currency">The currency of the amount.</param>
    /// <param name="settings">The account settings that go into the request.</param>
    /// <returns>The request body.</returns>
    public static CheckoutComPaymentPageRequestWire For(
        PaymentInstruction instruction,
        CheckoutComCurrency currency,
        CheckoutComPageSettings settings)
    {
        var description = string.IsNullOrWhiteSpace(instruction.Description)
            ? instruction.OrderNumber
            : instruction.Description;
        return new CheckoutComPaymentPageRequestWire(
            instruction.AmountMinor,
            currency.Alpha,
            instruction.OrderNumber,
            description,
            instruction.ReturnUrl,
            instruction.ReturnUrl,
            instruction.ReturnUrl,
            new CheckoutComPageMetadataWire(instruction.OrderNumber),
            new CheckoutComBillingWire(new CheckoutComBillingAddressWire(
                CheckoutComCountries.Normalize(instruction.BillingCountry) ?? settings.BillingCountry)),
            settings.ProcessingChannelId,
            CheckoutComLocales.FromLanguage(instruction.Language),
            true,
            CheckoutComPayerEmails.Normalize(instruction.PayerEmail) is { } email
                ? new CheckoutComCustomerWire(email)
                : null,
            NamedOrNull(settings.AllowedPaymentMethods),
            NamedOrNull(settings.DisabledPaymentMethods));
    }

    /// <summary>Keeps a payment method list that names methods and drops one that names none.</summary>
    /// <param name="methods">The ids of the settings.</param>
    /// <returns>The list, or <see langword="null"/> when it is empty, so the request leaves the member out.</returns>
    private static IReadOnlyList<string>? NamedOrNull(IReadOnlyList<string> methods)
    {
        return methods.Count == 0 ? null : methods;
    }
}
