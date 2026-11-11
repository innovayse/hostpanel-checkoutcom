namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Domain.Enums;

/// <summary>
/// The status of a payment as the Payments API reports it (<c>Captured</c>, <c>Declined</c> and so on). Read with
/// <see cref="CheckoutComStatusWords.Parse{TEnum}"/>. Only the statuses the plugin names are listed; any other word
/// reads as <see cref="Unknown"/>. <see cref="Pending"/> and <see cref="Authorized"/> are never tested for: they are
/// listed as vocabulary, and are treated as not finished like every unlisted status. Values start at 1.
/// </summary>
internal enum CheckoutComPaymentStatus
{
    /// <summary>A status this plugin does not know; treated as not finished.</summary>
    Unknown = 1,

    /// <summary>The payment is started and waits for the payer or the payment method.</summary>
    Pending = 2,

    /// <summary>The payment is authorized and not yet captured; no money has moved.</summary>
    Authorized = 3,

    /// <summary>The authorization was voided.</summary>
    Voided = 4,

    /// <summary>The payment was captured: the money is taken.</summary>
    Captured = 5,

    /// <summary>The payment was captured and part of it was refunded since.</summary>
    PartiallyRefunded = 6,

    /// <summary>The payment was captured and all of it was refunded since.</summary>
    Refunded = 7,

    /// <summary>The payment was declined.</summary>
    Declined = 8,

    /// <summary>The payment was cancelled.</summary>
    Canceled = 9,

    /// <summary>The payment lapsed.</summary>
    Expired = 10,

    /// <summary>The payment was paid, the final status of a payment method that has no separate capture.</summary>
    Paid = 11,
}
