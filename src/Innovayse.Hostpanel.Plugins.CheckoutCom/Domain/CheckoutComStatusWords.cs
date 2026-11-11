using System.Text;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;

/// <summary>
/// Reads Checkout.com's status words into this plugin's enums and bounds the text passed on to the host.
/// </summary>
internal static class CheckoutComStatusWords
{
    /// <summary>The longest status text handed to the host; Checkout.com's own words are far shorter.</summary>
    private const int MaxHostTextLength = 64;

    /// <summary>The separator between the words of a status, as in <c>Payment Received</c>.</summary>
    private const char WordSeparator = ' ';

    /// <summary>
    /// Reads a status word such as <c>Payment Received</c> into the enum member named <c>PaymentReceived</c>. The word
    /// must equal the member name split at its capitals, with a single space between the words; only the case does not
    /// matter. Nothing else matches, so a list such as <c>Voided,Pending</c>, a number, a flag sum, a word without its
    /// spaces or one spelt out letter by letter never reads as a member. Anything else answers
    /// <paramref name="unknown"/>, so a status Checkout.com adds later never throws and never counts as success.
    /// </summary>
    /// <typeparam name="TEnum">The status enum.</typeparam>
    /// <param name="raw">The status word as Checkout.com sent it; may be <see langword="null"/>.</param>
    /// <param name="unknown">The member to answer for a word that is not understood.</param>
    /// <returns>The member that names the word, or <paramref name="unknown"/>.</returns>
    public static TEnum Parse<TEnum>(string? raw, TEnum unknown)
        where TEnum : struct, Enum
    {
        foreach (var name in Enum.GetNames<TEnum>())
        {
            if (string.Equals(SplitAtCapitals(name), raw, StringComparison.OrdinalIgnoreCase))
            {
                return Enum.Parse<TEnum>(name);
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

    /// <summary>Writes a member name the way Checkout.com writes a status: a space before each later capital.</summary>
    /// <param name="name">The member name, such as <c>PaymentReceived</c>.</param>
    /// <returns>The words, such as <c>Payment Received</c>.</returns>
    private static string SplitAtCapitals(string name)
    {
        var words = new StringBuilder(name.Length + 2);
        foreach (var c in name)
        {
            if (char.IsAsciiLetterUpper(c) && words.Length > 0)
            {
                words.Append(WordSeparator);
            }

            words.Append(c);
        }

        return words.ToString();
    }
}
