namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure;

/// <summary>The names of the calls this plugin makes, as they appear in an exception message and a log line.</summary>
internal static class CheckoutComOperations
{
    /// <summary>Creating a hosted payments page.</summary>
    public const string CreatePaymentPage = "create payment page";

    /// <summary>Reading a hosted payments page.</summary>
    public const string GetPaymentPage = "get payment page";

    /// <summary>Reading a payment.</summary>
    public const string GetPayment = "get payment";

    /// <summary>Listing the actions of a payment.</summary>
    public const string ListActions = "list actions";

    /// <summary>Creating a refund.</summary>
    public const string CreateRefund = "create refund";

    /// <summary>Creating a void.</summary>
    public const string CreateVoid = "create void";
}
