namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Domain.Enums;

/// <summary>
/// Why the plugin refused to act on what Checkout.com said or on what it was asked to do. The gateway and the tests
/// decide by the kind, never by the text of the message. Values start at 1 and a number is never reused.
/// </summary>
internal enum CheckoutComRefusalKind
{
    /// <summary>The page exists in the other environment than the one the plugin is set to.</summary>
    ModeMismatch = 1,

    /// <summary>The payment to refund is not one that was paid.</summary>
    NotPaid = 2,

    /// <summary>The page to refund is known to Checkout.com but holds no payment.</summary>
    NoPaymentOnPage = 3,

    /// <summary>The answer is for another page or payment than the one that was asked for.</summary>
    AnswerForAnotherResource = 4,

    /// <summary>The total refunded of the payment is missing or is not a whole number of at least zero.</summary>
    RefundedTotalUnreadable = 5,

    /// <summary>A retry of a refund cannot be told from a new refund.</summary>
    RetryAmbiguous = 6,

    /// <summary>The answer to a page request names a redirect address that is not Checkout.com's.</summary>
    ForeignRedirect = 7,

    /// <summary>The answer to a refund request names no refund action.</summary>
    MissingActionId = 8,

    /// <summary>Checkout.com does not know the page to refund, in this environment or in the other one.</summary>
    PageUnknown = 9,

    /// <summary>The answer to a page request names no page id or no redirect address.</summary>
    MissingPage = 10,

    /// <summary>The host sent no usable e-mail address for a client whose customer record is to be made.</summary>
    CustomerEmailMissing = 11,

    /// <summary>The customer found for the e-mail address belongs to another client, so its cards are not shared.</summary>
    CustomerOfAnotherClient = 12,

    /// <summary>The answer to a customer request names no customer id.</summary>
    MissingCustomer = 13,

    /// <summary>The stored card is not one of the customer's, so it is never changed, removed or charged.</summary>
    CardNotOfCustomer = 14,

    /// <summary>The answer to a charge names no payment, or one that is not the payment that was asked for.</summary>
    ChargeUnreadable = 15,

    /// <summary>The address Checkout.com sends the payer to for authentication is not an https address.</summary>
    ForeignAuthenticationAddress = 16,
}
