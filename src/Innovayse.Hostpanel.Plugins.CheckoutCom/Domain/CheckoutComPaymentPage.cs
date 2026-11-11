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
internal sealed record CheckoutComPaymentPage(string? Id, string? Status, string? PaymentId, string? RedirectUrl)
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
}
