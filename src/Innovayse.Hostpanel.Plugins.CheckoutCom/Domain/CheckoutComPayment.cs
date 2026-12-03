namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;

/// <summary>A payment as the plugin understands it, free of any wire format.</summary>
/// <param name="Id">The payment id.</param>
/// <param name="Status">The payment status word exactly as Checkout.com wrote it, for example <c>Captured</c>.</param>
/// <param name="CurrencyCode">
/// The alphabetic currency code of the payment, or <see langword="null"/> when missing.
/// </param>
/// <param name="AmountMinor">
/// The payment amount in minor units, or <see langword="null"/> when it is missing or is not a whole number.
/// </param>
/// <param name="RefundedMinor">
/// The total refunded so far in minor units, or <see langword="null"/> when it is missing or is not a whole number.
/// </param>
/// <param name="Reference">The reference the payment was made with, or <see langword="null"/>.</param>
/// <param name="CustomerId">The id of the customer the payment belongs to, or <see langword="null"/> when none.</param>
/// <param name="Source">The card the payment was made with, or <see langword="null"/> when it names none.</param>
/// <param name="SaveRequested">
/// Whether the plugin asked Checkout.com to store the card of this payment, read from the metadata the plugin put on
/// the payment.
/// </param>
internal sealed record CheckoutComPayment(
    string? Id,
    string? Status,
    string? CurrencyCode,
    long? AmountMinor,
    long? RefundedMinor,
    string? Reference = null,
    string? CustomerId = null,
    CheckoutComInstrument? Source = null,
    bool SaveRequested = false)
{
    /// <summary>
    /// Tells whether this answer is for the payment that was asked about. Every use of an answer checks it first, so an
    /// answer for another payment is never paid or refunded in the name of the one asked for.
    /// </summary>
    /// <param name="requestedId">The payment id that was asked about.</param>
    /// <returns><see langword="true"/> when the answer carries exactly that id.</returns>
    public bool IsFor(string requestedId)
    {
        return string.Equals(Id, requestedId, StringComparison.Ordinal);
    }
}
