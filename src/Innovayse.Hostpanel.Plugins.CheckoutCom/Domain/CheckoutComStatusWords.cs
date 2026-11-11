using System.Diagnostics.CodeAnalysis;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;

/// <summary>
/// Reads Checkout.com's status words into this plugin's enums and bounds the text passed on to the host.
/// </summary>
internal static class CheckoutComStatusWords
{
    /// <summary>The longest status text handed to the host; Checkout.com's own words are far shorter.</summary>
    private const int MaxHostTextLength = 64;

    /// <summary>The one separator a status word may hold between its words.</summary>
    private const char WordSeparator = ' ';

    /// <summary>
    /// Reads a status word such as <c>Payment Received</c> into the enum member named <c>PaymentReceived</c>. Only a
    /// single member name matches: the word may hold letters and single spaces between words and nothing else, so a
    /// list such as <c>Voided,Pending</c>, a number or a flag sum never reads as the member whose value it adds up to.
    /// The case does not matter. Anything else answers <paramref name="unknown"/>, so a status Checkout.com adds
    /// later never throws and never counts as success.
    /// </summary>
    /// <typeparam name="TEnum">The status enum.</typeparam>
    /// <param name="raw">The status word as Checkout.com sent it; may be <see langword="null"/>.</param>
    /// <param name="unknown">The member to answer for a word that is not understood.</param>
    /// <returns>The member that names the word, or <paramref name="unknown"/>.</returns>
    public static TEnum Parse<TEnum>(string? raw, TEnum unknown)
        where TEnum : struct, Enum
    {
        if (!IsWords(raw))
        {
            return unknown;
        }

        var word = raw.Replace(WordSeparator.ToString(), string.Empty, StringComparison.Ordinal);
        foreach (var name in Enum.GetNames<TEnum>())
        {
            if (string.Equals(name, word, StringComparison.OrdinalIgnoreCase))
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

    /// <summary>Tells whether a text is made of letters and single spaces between words only.</summary>
    /// <param name="raw">The text.</param>
    /// <returns><see langword="true"/> for a non-empty text with no leading, trailing or doubled space.</returns>
    private static bool IsWords([NotNullWhen(true)] string? raw)
    {
        return !string.IsNullOrEmpty(raw)
            && raw.All(c => char.IsAsciiLetter(c) || c == WordSeparator)
            && raw[0] != WordSeparator
            && raw[^1] != WordSeparator
            && !raw.Contains("  ", StringComparison.Ordinal);
    }
}
