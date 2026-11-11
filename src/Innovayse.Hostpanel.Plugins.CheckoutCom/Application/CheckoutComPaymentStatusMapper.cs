using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Application;

/// <summary>Turns a Checkout.com payment into the status the host understands.</summary>
internal static class CheckoutComPaymentStatusMapper
{
    /// <summary>
    /// Maps a payment. A payment is paid only when Checkout.com says it took the money and the answer checks out: it is the
    /// payment that was asked for, in a currency this plugin knows, with a positive amount that reads as a whole number of
    /// minor units. Otherwise it is pending, which credits nothing, so a half-readable answer never pays an invoice. A
    /// declined, cancelled, expired or voided payment is declined, and everything Checkout.com has not finished or a status
    /// this plugin does not know is pending.
    /// </summary>
    /// <param name="payment">The payment as Checkout.com reports it.</param>
    /// <param name="requestedPaymentId">The payment id that was asked about.</param>
    /// <param name="logger">Logger for the warning written when an answer does not check out.</param>
    /// <returns>The mapped status, with the payment id as transaction id and the amount when paid.</returns>
    public static GatewayPaymentStatus Map(CheckoutComPayment payment, string requestedPaymentId, ILogger logger)
    {
        var status = CheckoutComWire.Parse(payment.Status, CheckoutComPaymentStatus.Unknown);
        if (!payment.IsFor(requestedPaymentId))
        {
            logger.LogWarning(
                "Checkout.com payment {PaymentId} was asked for but the answer is for another payment, so it is reported as pending",
                requestedPaymentId);
            return new GatewayPaymentStatus(GatewayPaymentState.Pending, null, payment.Status);
        }

        if (CheckoutComPaymentStates.IsPaid(status))
        {
            return MapPaid(payment, requestedPaymentId, status, logger);
        }

        return CheckoutComPaymentStates.IsDeclined(status)
            ? new GatewayPaymentStatus(GatewayPaymentState.Declined, null, payment.Status)
            : new GatewayPaymentStatus(GatewayPaymentState.Pending, null, payment.Status);
    }

    /// <summary>Maps a payment Checkout.com calls paid, failing closed when its currency or amount does not check out.</summary>
    /// <param name="payment">The payment as Checkout.com reports it; its id was checked by the caller.</param>
    /// <param name="requestedPaymentId">The payment id that was asked about.</param>
    /// <param name="status">The parsed status, for the log.</param>
    /// <param name="logger">Logger for the warning.</param>
    /// <returns>Paid when the currency and amount are both good, otherwise pending.</returns>
    private static GatewayPaymentStatus MapPaid(CheckoutComPayment payment, string requestedPaymentId, CheckoutComPaymentStatus status, ILogger logger)
    {
        var currency = CheckoutComCurrencies.FromAlpha(payment.CurrencyCode);
        if (currency is null || payment.AmountMinor is not > 0)
        {
            logger.LogWarning(
                "Checkout.com payment {PaymentId} reads {Status} but its currency or amount does not check out, so it is reported as pending",
                requestedPaymentId,
                status);
            return new GatewayPaymentStatus(GatewayPaymentState.Pending, null, payment.Status);
        }

        return new GatewayPaymentStatus(GatewayPaymentState.Paid, payment.Id, payment.Status, payment.AmountMinor, currency.Numeric);
    }
}
