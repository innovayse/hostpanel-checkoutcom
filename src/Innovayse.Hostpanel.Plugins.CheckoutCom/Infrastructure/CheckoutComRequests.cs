using System.Text.Json.Nodes;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure;

/// <summary>Builds the JSON bodies this plugin sends to Checkout.com.</summary>
internal static class CheckoutComRequests
{
    /// <summary>The metadata member that carries the host's order number on a payment page.</summary>
    private const string OrderNumberMember = "orderNumber";

    /// <summary>
    /// Builds the create-page body: one hosted payments page, with the payer returned to the host's URL whatever the outcome
    /// (the host reads the outcome from the status, not from the URL). The amount is the host's whole number of minor units.
    /// </summary>
    /// <param name="instruction">The host's payment instruction.</param>
    /// <param name="currency">The currency of the amount.</param>
    /// <param name="settings">The account settings that go into the request.</param>
    /// <returns>The JSON body.</returns>
    public static string CreatePaymentPage(PaymentInstruction instruction, CheckoutComCurrency currency, CheckoutComPageSettings settings)
    {
        var body = new JsonObject
        {
            ["amount"] = instruction.AmountMinor,
            ["currency"] = currency.Alpha,
            ["reference"] = instruction.OrderNumber,
            ["description"] = string.IsNullOrWhiteSpace(instruction.Description) ? instruction.OrderNumber : instruction.Description,
            ["success_url"] = instruction.ReturnUrl,
            ["cancel_url"] = instruction.ReturnUrl,
            ["failure_url"] = instruction.ReturnUrl,
            ["metadata"] = new JsonObject { [OrderNumberMember] = instruction.OrderNumber },
        };
        if (settings.ProcessingChannelId is not null)
        {
            body["processing_channel_id"] = settings.ProcessingChannelId;
        }

        if (settings.BillingCountry is not null)
        {
            body["billing"] = new JsonObject { ["address"] = new JsonObject { ["country"] = settings.BillingCountry } };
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
            ["amount"] = amountMinor,
            ["reference"] = reference,
        };
        return body.ToJsonString();
    }
}
