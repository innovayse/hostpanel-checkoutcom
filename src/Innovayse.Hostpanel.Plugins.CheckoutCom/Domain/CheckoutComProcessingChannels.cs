namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;

/// <summary>Checks the processing channel id sent with a payment page.</summary>
internal static class CheckoutComProcessingChannels
{
    /// <summary>The prefix every processing channel id starts with.</summary>
    private const string Prefix = "pc_";

    /// <summary>The longest id accepted, prefix included.</summary>
    private const int MaxLength = 64;

    /// <summary>Tells whether a text has the shape of a processing channel id.</summary>
    /// <param name="id">The id as saved.</param>
    /// <returns>
    /// <see langword="true"/> for the <c>pc_</c> prefix followed by 1 to 61 lower case ASCII letters or digits, so the
    /// id cannot carry anything into the request but an identifier.
    /// </returns>
    public static bool IsValid(string id)
    {
        return id.Length > Prefix.Length
            && id.Length <= MaxLength
            && id.StartsWith(Prefix, StringComparison.Ordinal)
            && id[Prefix.Length..].All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c));
    }
}
