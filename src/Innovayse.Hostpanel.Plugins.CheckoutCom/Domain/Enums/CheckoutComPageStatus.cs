namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Domain.Enums;

/// <summary>
/// The status of a hosted payments page as Checkout.com reports it (<c>Payment Pending</c>, <c>Payment Received</c> and
/// <c>Expired</c>). Read with <see cref="CheckoutComWire.Parse{TEnum}"/>, which ignores the spaces. Values start at 1.
/// </summary>
internal enum CheckoutComPageStatus
{
    /// <summary>A status this plugin does not know; treated as not finished.</summary>
    Unknown = 1,

    /// <summary>The page was created and the payer has not paid yet.</summary>
    PaymentPending = 2,

    /// <summary>The payer made a payment on the page; its id is the page's payment id.</summary>
    PaymentReceived = 3,

    /// <summary>The page lapsed before any payment was made.</summary>
    Expired = 4,
}
