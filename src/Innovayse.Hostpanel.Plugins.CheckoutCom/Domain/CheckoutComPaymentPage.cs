using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;

/// <summary>A hosted payments page as the plugin understands it, free of any wire format.</summary>
/// <param name="Id">The page id; the gateway order id of this plugin.</param>
/// <param name="Status">
/// The page status word exactly as Checkout.com wrote it, for example <c>Payment Received</c>.
/// </param>
/// <param name="PaymentId">
/// The id of the payment made on the page, or <see langword="null"/> when Checkout.com named none.
/// </param>
/// <param name="RedirectUrl">
/// The address the payer is sent to, or <see langword="null"/> when Checkout.com named none.
/// </param>
/// <param name="Amount">The amount the page asks for in minor units, or <see langword="null"/> when none is named.</param>
/// <param name="Currency">The alphabetic currency code of the page, or <see langword="null"/>.</param>
/// <param name="Reference">The reference the page was created with, or <see langword="null"/>.</param>
internal sealed record CheckoutComPaymentPage(
    string? Id,
    string? Status,
    string? PaymentId,
    string? RedirectUrl,
    long? Amount = null,
    string? Currency = null,
    string? Reference = null)
{
    /// <summary>
    /// Tells whether this answer is for the page that was asked about. Every use of an answer checks it first, so an
    /// answer for another page is never read as the state of the one asked for.
    /// </summary>
    /// <param name="requestedId">The page id the host asked about.</param>
    /// <returns><see langword="true"/> when the answer carries exactly that id.</returns>
    public bool IsFor(string requestedId)
    {
        return string.Equals(Id, requestedId, StringComparison.Ordinal);
    }

    /// <summary>
    /// Tells whether this page can be handed to the payer again for a payment of the given order: it is the page asked
    /// about, it still accepts a payment, and it was made for the same reference, amount and currency, so a changed
    /// invoice never reuses a page of the old amount.
    /// </summary>
    /// <param name="requestedId">The page id that was read.</param>
    /// <param name="reference">The order number of the new payment.</param>
    /// <param name="amountMinor">The amount of the new payment in minor units.</param>
    /// <param name="currencyAlpha">The alphabetic currency code of the new payment.</param>
    /// <returns><see langword="true"/> when nothing differs and the page is still open.</returns>
    public bool CanBeReusedFor(string requestedId, string reference, long amountMinor, string currencyAlpha)
    {
        return IsFor(requestedId)
            && CheckoutComStatusWords.Parse(Status, CheckoutComPageStatus.Unknown) == CheckoutComPageStatus.PaymentPending
            && string.Equals(Reference, reference, StringComparison.Ordinal)
            && Amount == amountMinor
            && string.Equals(Currency, currencyAlpha, StringComparison.Ordinal)
            && !string.IsNullOrEmpty(RedirectUrl);
    }
}
