using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;

/// <summary>Groups the payment statuses by what they mean for the host, in one place.</summary>
internal static class CheckoutComPaymentStates
{
    /// <summary>
    /// Tells whether the payer's money was taken. A payment refunded since is still one that was paid, so it reads as paid
    /// and a later look never turns a settled invoice back into an unpaid one.
    /// </summary>
    /// <param name="status">The parsed payment status.</param>
    /// <returns><see langword="true"/> for captured, paid, partially refunded and refunded.</returns>
    public static bool IsPaid(CheckoutComPaymentStatus status)
    {
        return status is CheckoutComPaymentStatus.Captured
            or CheckoutComPaymentStatus.Paid
            or CheckoutComPaymentStatus.PartiallyRefunded
            or CheckoutComPaymentStatus.Refunded;
    }

    /// <summary>Tells whether the payment ended without taking money, for good.</summary>
    /// <param name="status">The parsed payment status.</param>
    /// <returns><see langword="true"/> for declined, cancelled, expired and voided.</returns>
    public static bool IsDeclined(CheckoutComPaymentStatus status)
    {
        return status is CheckoutComPaymentStatus.Declined
            or CheckoutComPaymentStatus.Canceled
            or CheckoutComPaymentStatus.Expired
            or CheckoutComPaymentStatus.Voided;
    }
}
