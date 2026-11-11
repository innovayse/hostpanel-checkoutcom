namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;

/// <summary>Reads Checkout.com's status words into this plugin's enums.</summary>
internal static class CheckoutComWire
{
    /// <summary>
    /// Reads a status word such as <c>Payment Received</c> into the enum member named <c>PaymentReceived</c>: white space is
    /// ignored and the case does not matter. A word that is empty, numeric or not a member answers
    /// <paramref name="unknown"/>, so a status Checkout.com adds later never throws and never counts as success.
    /// </summary>
    /// <typeparam name="TEnum">The status enum.</typeparam>
    /// <param name="raw">The status word as Checkout.com sent it; may be <see langword="null"/>.</param>
    /// <param name="unknown">The member to answer for a word that is not understood.</param>
    /// <returns>The member that names the word, or <paramref name="unknown"/>.</returns>
    public static TEnum Parse<TEnum>(string? raw, TEnum unknown)
        where TEnum : struct, Enum
    {
        var word = raw is null ? string.Empty : string.Concat(raw.Where(c => !char.IsWhiteSpace(c)));
        if (word.Length == 0 || char.IsDigit(word[0]))
        {
            return unknown;
        }

        return Enum.TryParse(word, true, out TEnum value) && Enum.IsDefined(value) ? value : unknown;
    }
}
