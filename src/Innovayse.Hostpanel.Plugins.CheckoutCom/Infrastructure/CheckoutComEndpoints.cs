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
}
