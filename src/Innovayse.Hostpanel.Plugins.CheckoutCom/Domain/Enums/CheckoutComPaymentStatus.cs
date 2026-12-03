namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Domain.Enums;

/// <summary>
/// The status of a payment as the Payments API reports it (<c>Captured</c>, <c>Declined</c> and so on). Read with
/// <see cref="CheckoutComStatusWords.Parse{TEnum}"/>. Only the statuses the plugin tests for are listed; any other
/// word, such as <c>Pending</c>, reads as <see cref="Unknown"/> and is treated as not finished.
/// Values start at 1.
/// </summary>
internal enum CheckoutComPaymentStatus
{
    /// <summary>A status this plugin does not test for; treated as not finished.</summary>
    Unknown = 1,

    /// <summary>The authorization was voided.</summary>
    Voided = 2,

    /// <summary>The payment was captured: the money is taken.</summary>
    Captured = 3,

    /// <summary>The payment was captured and part of it was refunded since.</summary>
    PartiallyRefunded = 4,

    /// <summary>The payment was captured and all of it was refunded since.</summary>
    Refunded = 5,

    /// <summary>The payment was declined.</summary>
    Declined = 6,

    /// <summary>The payment was cancelled.</summary>
    Canceled = 7,

    /// <summary>The payment lapsed.</summary>
    Expired = 8,

    /// <summary>The payment was paid, the final status of a payment method that has no separate capture.</summary>
    Paid = 9,

    /// <summary>
    /// The payment was authorized and not captured: the money is held, not taken, and only a void gives it back.
    /// </summary>
    Authorized = 10,

    /// <summary>The card was verified without taking money, the final status of a zero amount payment.</summary>
    CardVerified = 11,
}
