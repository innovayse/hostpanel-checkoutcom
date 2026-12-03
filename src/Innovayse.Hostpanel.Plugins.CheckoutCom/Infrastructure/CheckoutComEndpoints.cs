namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure;

/// <summary>The Checkout.com API paths this plugin calls.</summary>
internal static class CheckoutComEndpoints
{
    /// <summary>The path segment of the hosted payments pages collection.</summary>
    private const string HostedPaymentsSegment = "hosted-payments";

    /// <summary>The path segment of the payments collection.</summary>
    private const string PaymentsSegment = "payments";

    /// <summary>The path segment of the actions of a payment.</summary>
    private const string ActionsSegment = "actions";

    /// <summary>The path segment of the refunds of a payment.</summary>
    private const string RefundsSegment = "refunds";

    /// <summary>The path segment of the voids of a payment.</summary>
    private const string VoidsSegment = "voids";

    /// <summary>The path segment of the customers collection.</summary>
    private const string CustomersSegment = "customers";

    /// <summary>The path segment of the instruments collection.</summary>
    private const string InstrumentsSegment = "instruments";

    /// <summary>The path segment of the disputes collection.</summary>
    private const string DisputesSegment = "disputes";

    /// <summary>The name of the query parameter that filters payments by reference.</summary>
    private const string ReferenceParameter = "reference";

    /// <summary>The name of the query parameter that filters disputes by payment.</summary>
    private const string PaymentIdParameter = "payment_id";

    /// <summary>The customers collection: create a customer.</summary>
    public const string Customers = "/" + CustomersSegment;

    /// <summary>The payments collection: create a payment.</summary>
    public const string Payments = "/" + PaymentsSegment;

    /// <summary>The hosted payments pages collection: create a page.</summary>
    public const string HostedPayments = "/" + HostedPaymentsSegment;

    /// <summary>Gets the path of one hosted payments page.</summary>
    /// <param name="pageId">The page id; escaped so it can never change the path.</param>
    /// <returns>The path.</returns>
    public static string HostedPayment(string pageId)
    {
        return $"{HostedPayments}/{Uri.EscapeDataString(pageId)}";
    }

    /// <summary>Gets the path of one payment.</summary>
    /// <param name="paymentId">The payment id; escaped so it can never change the path.</param>
    /// <returns>The path.</returns>
    public static string Payment(string paymentId)
    {
        return $"/{PaymentsSegment}/{Uri.EscapeDataString(paymentId)}";
    }

    /// <summary>Gets the path of the actions of one payment.</summary>
    /// <param name="paymentId">The payment id; escaped so it can never change the path.</param>
    /// <returns>The path.</returns>
    public static string Actions(string paymentId)
    {
        return $"{Payment(paymentId)}/{ActionsSegment}";
    }

    /// <summary>Gets the path of the refunds of one payment, for creating one.</summary>
    /// <param name="paymentId">The payment id; escaped so it can never change the path.</param>
    /// <returns>The path.</returns>
    public static string Refunds(string paymentId)
    {
        return $"{Payment(paymentId)}/{RefundsSegment}";
    }

    /// <summary>Gets the path of the voids of one payment, for creating one.</summary>
    /// <param name="paymentId">The payment id; escaped so it can never change the path.</param>
    /// <returns>The path.</returns>
    public static string Voids(string paymentId)
    {
        return $"{Payment(paymentId)}/{VoidsSegment}";
    }

    /// <summary>Gets the path of one customer.</summary>
    /// <param name="customerId">The customer id; escaped so it can never change the path.</param>
    /// <returns>The path.</returns>
    public static string Customer(string customerId)
    {
        return $"{Customers}/{Uri.EscapeDataString(customerId)}";
    }

    /// <summary>Gets the path of one stored instrument.</summary>
    /// <param name="instrumentId">The instrument id; escaped so it can never change the path.</param>
    /// <returns>The path.</returns>
    public static string Instrument(string instrumentId)
    {
        return $"/{InstrumentsSegment}/{Uri.EscapeDataString(instrumentId)}";
    }

    /// <summary>Gets the path that lists the payments made with one reference.</summary>
    /// <param name="reference">The reference; escaped so it can never add a parameter.</param>
    /// <returns>The path with its query.</returns>
    public static string PaymentsByReference(string reference)
    {
        return $"{Payments}?{ReferenceParameter}={Uri.EscapeDataString(reference)}";
    }

    /// <summary>Gets the path that lists the disputes of one payment.</summary>
    /// <param name="paymentId">The payment id; escaped so it can never add a parameter.</param>
    /// <returns>The path with its query.</returns>
    public static string DisputesOfPayment(string paymentId)
    {
        return $"/{DisputesSegment}?{PaymentIdParameter}={Uri.EscapeDataString(paymentId)}";
    }
}
