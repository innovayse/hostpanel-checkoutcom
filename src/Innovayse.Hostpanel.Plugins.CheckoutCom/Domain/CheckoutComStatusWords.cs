using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;

/// <summary>
/// Reads Checkout.com's status words into this plugin's enums and bounds the text passed on to the host.
/// </summary>
internal static class CheckoutComStatusWords
{
    /// <summary>The longest status text handed to the host; Checkout.com's own words are far shorter.</summary>
    private const int MaxHostTextLength = 64;

    /// <summary>
    /// The spellings Checkout.com documents for the words this plugin tests for, one row per enum member. The words are
    /// written out here, not derived from the member names, so renaming a member never changes what is read. The
    /// <c>Unknown</c> members have no row: they are what every other word reads as.
    /// </summary>
    private static readonly IReadOnlyList<KeyValuePair<Enum, string>> Words =
    [
        new KeyValuePair<Enum, string>(CheckoutComPageStatus.PaymentReceived, "Payment Received"),
        new KeyValuePair<Enum, string>(CheckoutComPageStatus.Expired, "Expired"),
        new KeyValuePair<Enum, string>(CheckoutComPageStatus.PaymentPending, "Payment Pending"),
        new KeyValuePair<Enum, string>(CheckoutComPaymentStatus.Voided, "Voided"),
        new KeyValuePair<Enum, string>(CheckoutComPaymentStatus.Captured, "Captured"),
        new KeyValuePair<Enum, string>(CheckoutComPaymentStatus.PartiallyRefunded, "Partially Refunded"),
        new KeyValuePair<Enum, string>(CheckoutComPaymentStatus.Refunded, "Refunded"),
        new KeyValuePair<Enum, string>(CheckoutComPaymentStatus.Declined, "Declined"),
        new KeyValuePair<Enum, string>(CheckoutComPaymentStatus.Canceled, "Canceled"),
        new KeyValuePair<Enum, string>(CheckoutComPaymentStatus.Expired, "Expired"),
        new KeyValuePair<Enum, string>(CheckoutComPaymentStatus.Paid, "Paid"),
        new KeyValuePair<Enum, string>(CheckoutComPaymentStatus.Authorized, "Authorized"),
        new KeyValuePair<Enum, string>(CheckoutComPaymentStatus.CardVerified, "Card Verified"),
        new KeyValuePair<Enum, string>(CheckoutComActionType.Refund, "Refund"),
        new KeyValuePair<Enum, string>(CheckoutComActionType.Void, "Void"),
    ];

    /// <summary>
    /// Reads a status word such as <c>Payment Received</c> into the enum member whose documented spelling it is. The
    /// word must equal the spelling exactly, case included: a different case, a list such as <c>Voided,Pending</c>, a
    /// number, a flag sum, a word without its spaces or one spelt out letter by letter never reads as a member.
    /// Anything else answers <paramref name="unknown"/>, so a status Checkout.com adds later never throws and never
    /// counts as success.
    /// </summary>
    /// <typeparam name="TEnum">The status enum.</typeparam>
    /// <param name="raw">The status word as Checkout.com sent it; may be <see langword="null"/>.</param>
    /// <param name="unknown">The member to answer for a word that is not understood.</param>
    /// <returns>The member that names the word, or <paramref name="unknown"/>.</returns>
    public static TEnum Parse<TEnum>(string? raw, TEnum unknown)
        where TEnum : struct, Enum
    {
        foreach (var (member, word) in Words)
        {
            if (member is TEnum known && string.Equals(word, raw, StringComparison.Ordinal))
            {
                return known;
            }
        }

        return unknown;
    }

    /// <summary>Bounds a status text before it is handed to the host as the raw status.</summary>
    /// <param name="raw">The status text as Checkout.com wrote it; may be <see langword="null"/>.</param>
    /// <returns>The text, cut to 64 characters; <see langword="null"/> stays <see langword="null"/>.</returns>
    public static string? ForHost(string? raw)
    {
        return raw is { Length: > MaxHostTextLength } ? raw[..MaxHostTextLength] : raw;
    }
}
