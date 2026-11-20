namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;

/// <summary>
/// Reads the payment method lists of the settings: the methods the payments page may offer and the ones it must not.
/// A method is named by the lower case id Checkout.com uses, such as <c>card</c> or <c>applepay</c>, so a list can
/// carry nothing into the request but identifiers.
/// </summary>
internal static class CheckoutComPaymentMethods
{
    /// <summary>The character that separates the ids in a saved list.</summary>
    private const char Separator = ',';

    /// <summary>The most ids a list may name.</summary>
    private const int MaxMethods = 32;

    /// <summary>The longest id accepted.</summary>
    private const int MaxIdLength = 32;

    /// <summary>The character allowed inside an id besides lower case letters and digits.</summary>
    private const char IdJoiner = '_';

    /// <summary>Reads a saved list of payment method ids.</summary>
    /// <param name="saved">The list as saved, ids separated by commas; may be empty.</param>
    /// <param name="methods">The ids, trimmed and each once, in the order they were written; empty for no list.</param>
    /// <returns>
    /// <see langword="true"/> when every id is 1 to 32 lower case letters, digits or underscores and the list names at
    /// most 32 of them; otherwise <see langword="false"/> and <paramref name="methods"/> is empty.
    /// </returns>
    public static bool TryParse(string? saved, out IReadOnlyList<string> methods)
    {
        methods = [];
        if (string.IsNullOrWhiteSpace(saved))
        {
            return true;
        }

        var ids = saved.Split(Separator, StringSplitOptions.TrimEntries);
        if (ids.Length > MaxMethods || ids.Any(id => !IsId(id)))
        {
            return false;
        }

        methods = ids.Distinct(StringComparer.Ordinal).ToList();
        return true;
    }

    /// <summary>Tells whether a text is a payment method id.</summary>
    /// <param name="id">The id, already trimmed.</param>
    /// <returns><see langword="true"/> for 1 to 32 lower case ASCII letters, digits or underscores.</returns>
    private static bool IsId(string id)
    {
        return id.Length is > 0 and <= MaxIdLength
            && id.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == IdJoiner);
    }
}
