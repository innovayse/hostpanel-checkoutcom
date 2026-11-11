namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Domain.Enums;

/// <summary>
/// Why the plugin refused to act on what Checkout.com said or on what it was asked to do. The gateway and the tests
/// decide by the kind, never by the text of the message. Values start at 1.
/// </summary>
internal enum CheckoutComRefusalKind
{
    /// <summary>The page exists in the other environment than the one the plugin is set to.</summary>
    ModeMismatch = 1,

    /// <summary>The payment to refund is not one that was paid.</summary>
    NotPaid = 2,

    /// <summary>The page to refund holds no payment.</summary>
    NoPaymentOnPage = 3,

    /// <summary>The answer is for another page or payment than the one that was asked for.</summary>
    AnswerForAnotherResource = 4,

    /// <summary>The total refunded of the payment is missing or is not a whole number of at least zero.</summary>
    RefundedTotalUnreadable = 5,

    /// <summary>A retry of a refund cannot be told from a new refund.</summary>
    RetryAmbiguous = 6,

    /// <summary>
    /// The answer to a page request names no page id, or names a redirect that is not Checkout.com's.
    /// </summary>
    ForeignRedirect = 7,

    /// <summary>The answer to a refund request names no refund action.</summary>
    MissingActionId = 8,
}
