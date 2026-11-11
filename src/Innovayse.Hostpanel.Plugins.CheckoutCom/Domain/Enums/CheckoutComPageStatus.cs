namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Domain.Enums;

/// <summary>
/// The status of a hosted payments page as Checkout.com reports it (<c>Payment Pending</c>, <c>Payment Received</c>
/// and <c>Expired</c>). Read with <see cref="CheckoutComStatusWords.Parse{TEnum}"/>. Members the code never tests for,
/// such as <see cref="PaymentPending"/>, are listed so the vocabulary is complete: they read as themselves and are
/// treated as not finished. Values start at 1.
/// </summary>
internal enum CheckoutComPageStatus
{
    /// <summary>A status this plugin does not know; treated as not finished.</summary>
    Unknown = 1,

    /// <summary>The page can still accept a payment; none has succeeded yet.</summary>
    PaymentPending = 2,

    /// <summary>A payment was received on the page; its id is the page's payment id.</summary>
    PaymentReceived = 3,

    /// <summary>The page lapsed before any payment was made.</summary>
    Expired = 4,
}
