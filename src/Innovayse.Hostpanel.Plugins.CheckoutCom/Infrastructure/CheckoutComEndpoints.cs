namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure;

/// <summary>The Checkout.com API paths this plugin calls.</summary>
internal static class CheckoutComEndpoints
{
    /// <summary>The hosted payments pages collection: create a page.</summary>
    public const string HostedPayments = "/hosted-payments";

    /// <summary>The payments collection, the root of every payment path.</summary>
    private const string Payments = "/payments";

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
        return $"{Payments}/{Uri.EscapeDataString(paymentId)}";
    }

    /// <summary>Gets the path of the actions of one payment.</summary>
    /// <param name="paymentId">The payment id; escaped so it can never change the path.</param>
    /// <returns>The path.</returns>
    public static string Actions(string paymentId)
    {
        return $"{Payment(paymentId)}/actions";
    }

    /// <summary>Gets the path of the refunds of one payment, for creating one.</summary>
    /// <param name="paymentId">The payment id; escaped so it can never change the path.</param>
    /// <returns>The path.</returns>
    public static string Refunds(string paymentId)
    {
        return $"{Payment(paymentId)}/refunds";
    }
}
