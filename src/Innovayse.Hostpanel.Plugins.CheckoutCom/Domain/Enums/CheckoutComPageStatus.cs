namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Domain.Enums;

/// <summary>
/// The status of a hosted payments page as Checkout.com reports it. Read with
/// <see cref="CheckoutComStatusWords.Parse{TEnum}"/>. Only the statuses the plugin tests for are listed; any other
/// word reads as <see cref="Unknown"/> and is treated as not finished. Values start at
/// 1; 0 is not a status.
/// </summary>
internal enum CheckoutComPageStatus
{
    /// <summary>A status this plugin does not test for; treated as not finished.</summary>
    Unknown = 1,

    /// <summary>A payment was received on the page; its id is the page's payment id.</summary>
    PaymentReceived = 2,

    /// <summary>The page lapsed before any payment was made.</summary>
    Expired = 3,

    /// <summary>The page still accepts a payment, so it can be handed to the payer again.</summary>
    PaymentPending = 4,
}
