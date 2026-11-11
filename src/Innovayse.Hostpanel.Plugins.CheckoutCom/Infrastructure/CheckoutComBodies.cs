using System.Text.Json.Nodes;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure;

/// <summary>Builds the JSON bodies this plugin sends to Checkout.com.</summary>
internal static class CheckoutComBodies
{
    /// <summary>The member that carries an amount in minor units.</summary>
    private const string AmountMember = "amount";

    /// <summary>The member that carries the currency code.</summary>
    private const string CurrencyMember = "currency";

    /// <summary>The member that carries a reference, on a payment page and on a refund.</summary>
    private const string ReferenceMember = "reference";

    /// <summary>The member that carries the description of a payment page.</summary>
    private const string DescriptionMember = "description";

    /// <summary>The member that carries the address the payer returns to after paying.</summary>
    private const string SuccessUrlMember = "success_url";

    /// <summary>The member that carries the address the payer returns to after cancelling.</summary>
    private const string CancelUrlMember = "cancel_url";

    /// <summary>The member that carries the address the payer returns to after a failure.</summary>
    private const string FailureUrlMember = "failure_url";

    /// <summary>The member that carries the free-form metadata of a payment page.</summary>
    private const string MetadataMember = "metadata";

    /// <summary>The metadata member that carries the host's order number.</summary>
    private const string OrderNumberMember = "orderNumber";

    /// <summary>The member that carries the processing channel of a payment page.</summary>
    private const string ProcessingChannelMember = "processing_channel_id";

    /// <summary>The member that carries the billing details of a payment page.</summary>
    private const string BillingMember = "billing";

    /// <summary>The billing member that carries the address.</summary>
    private const string AddressMember = "address";

    /// <summary>The address member that carries the country.</summary>
    private const string CountryMember = "country";

    /// <summary>
    /// Builds the create-page body: one hosted payments page, with the payer returned to the host's URL whatever the
    /// outcome (the host reads the outcome from the status, not from the URL). The amount is the host's whole number of
    /// minor units, sent as it is and never rounded.
    /// </summary>
    /// <param name="instruction">The host's payment instruction.</param>
    /// <param name="currency">The currency of the amount.</param>
    /// <param name="settings">The account settings that go into the request.</param>
    /// <returns>The JSON body.</returns>
    public static string CreatePaymentPage(
        PaymentInstruction instruction,
        CheckoutComCurrency currency,
        CheckoutComPageSettings settings)
    {
        var description = string.IsNullOrWhiteSpace(instruction.Description)
            ? instruction.OrderNumber
            : instruction.Description;
        var body = new JsonObject
        {
            [AmountMember] = instruction.AmountMinor,
            [CurrencyMember] = currency.Alpha,
            [ReferenceMember] = instruction.OrderNumber,
            [DescriptionMember] = description,
            [SuccessUrlMember] = instruction.ReturnUrl,
            [CancelUrlMember] = instruction.ReturnUrl,
            [FailureUrlMember] = instruction.ReturnUrl,
            [MetadataMember] = new JsonObject { [OrderNumberMember] = instruction.OrderNumber },
            [BillingMember] = new JsonObject
            {
                [AddressMember] = new JsonObject { [CountryMember] = settings.BillingCountry },
            },
        };
        if (settings.ProcessingChannelId is not null)
        {
            body[ProcessingChannelMember] = settings.ProcessingChannelId;
        }

        return body.ToJsonString();
    }

    /// <summary>Builds the refund body for a payment.</summary>
    /// <param name="amountMinor">The amount to refund, in minor units.</param>
    /// <param name="reference">The reference stored on the refund action, which a retry looks the refund up by.</param>
    /// <returns>The JSON body.</returns>
    public static string Refund(long amountMinor, string reference)
    {
        var body = new JsonObject
        {
            [AmountMember] = amountMinor,
            [ReferenceMember] = reference,
        };
        return body.ToJsonString();
    }
}
