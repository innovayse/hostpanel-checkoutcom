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
/// <see langword="true"/> for a purchase: the payment is captured as soon as it is authorized, whatever the account
/// default, so an authorized payment never waits for a capture nobody makes. <see langword="null"/> for a card
/// verification, which takes no money and so has nothing to capture.
/// </param>
/// <param name="Customer">The payer's details, or <see langword="null"/> when the host knows no e-mail address.</param>
/// <param name="AllowPaymentMethods">
/// The payment methods the page may offer, or <see langword="null"/> when none are named.
/// </param>
/// <param name="DisabledPaymentMethods">The payment methods the page must not offer, or <see langword="null"/>.</param>
/// <param name="ThreeDs">The 3-D Secure setting: the payer is always authenticated.</param>
/// <param name="PaymentMethodConfiguration">
/// Asks Checkout.com to store the payer's card, or <see langword="null"/> to leave the member out.
/// </param>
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
    [property: JsonPropertyName("capture")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    bool? Capture,
    [property: JsonPropertyName("customer")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    CheckoutComCustomerWire? Customer,
    [property: JsonPropertyName("allow_payment_methods")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<string>? AllowPaymentMethods,
    [property: JsonPropertyName("disabled_payment_methods")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<string>? DisabledPaymentMethods,
    [property: JsonPropertyName("3ds")] CheckoutComThreeDsWire ThreeDs,
    [property: JsonPropertyName("payment_method_configuration")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    CheckoutComStoreCardWire? PaymentMethodConfiguration = null)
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
        // A stored customer is named by id and the card is stored with the payer's consent, which the host holds before it
        // sets SavePaymentMethod; otherwise the payer is only known by e-mail address.
        var saving = instruction.SavePaymentMethod && !string.IsNullOrWhiteSpace(instruction.CustomerRef);
        return new CheckoutComPaymentPageRequestWire(
            instruction.AmountMinor,
            currency.Alpha,
            instruction.OrderNumber,
            description,
            instruction.ReturnUrl,
            instruction.ReturnUrl,
            instruction.ReturnUrl,
            new CheckoutComPageMetadataWire(instruction.OrderNumber, saving ? true : null),
            BillingFor(CheckoutComCountries.Normalize(instruction.BillingCountry), settings),
            settings.ProcessingChannelId,
            CheckoutComLocales.FromLanguage(instruction.Language),
            true,
            saving
                ? new CheckoutComCustomerWire(null, instruction.CustomerRef)
                : CheckoutComPayerEmails.Normalize(instruction.PayerEmail) is { } email
                    ? new CheckoutComCustomerWire(email)
                    : null,
            NamedOrNull(settings.AllowedPaymentMethods),
            NamedOrNull(settings.DisabledPaymentMethods),
            new CheckoutComThreeDsWire(true),
            saving ? CheckoutComStoreCardWire.Enabled() : null);
    }

    /// <summary>
    /// Builds the request of a card verification: a page that takes no money and stores the card for a customer. It
    /// has no payer on the request, so the billing country is the fallback of the settings.
    /// </summary>
    /// <param name="customerId">The id of the customer the card is stored for.</param>
    /// <param name="reference">The reference of the verification, from <see cref="CheckoutComCardSaves.NewReference"/>.</param>
    /// <param name="returnUrl">The address the payer returns to, whatever the outcome.</param>
    /// <param name="currency">The currency of the verification.</param>
    /// <param name="settings">The account settings that go into the request.</param>
    /// <returns>The request body.</returns>
    public static CheckoutComPaymentPageRequestWire ForCardSave(
        string customerId,
        string reference,
        string returnUrl,
        CheckoutComCurrency currency,
        CheckoutComPageSettings settings)
    {
        return new CheckoutComPaymentPageRequestWire(
            0,
            currency.Alpha,
            reference,
            reference,
            returnUrl,
            returnUrl,
            returnUrl,
            new CheckoutComPageMetadataWire(reference, true),
            BillingFor(null, settings),
            settings.ProcessingChannelId,
            null,
            null,
            new CheckoutComCustomerWire(null, customerId),
            NamedOrNull(settings.AllowedPaymentMethods),
            NamedOrNull(settings.DisabledPaymentMethods),
            new CheckoutComThreeDsWire(true),
            CheckoutComStoreCardWire.Enabled());
    }

    /// <summary>Builds the billing details: the payer's own country when known, the fallback setting otherwise.</summary>
    /// <param name="country">The payer's country, already normalized, or <see langword="null"/>.</param>
    /// <param name="settings">The account settings.</param>
    /// <returns>The billing details.</returns>
    private static CheckoutComBillingWire BillingFor(string? country, CheckoutComPageSettings settings)
    {
        return new CheckoutComBillingWire(new CheckoutComBillingAddressWire(country ?? settings.BillingCountry));
    }

    /// <summary>Keeps a payment method list that names methods and drops one that names none.</summary>
    /// <param name="methods">The ids of the settings.</param>
    /// <returns>The list, or <see langword="null"/> when it is empty, so the request leaves the member out.</returns>
    private static IReadOnlyList<string>? NamedOrNull(IReadOnlyList<string> methods)
    {
        return methods.Count == 0 ? null : methods;
    }
}
