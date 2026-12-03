using System.Security.Cryptography;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;

/// <summary>
/// The reference of the page that stores a card without a purchase. The reference is how a finished session is told
/// from a purchase page when the host completes it, so a session id of an ordinary payment never stores a card.
/// </summary>
internal static class CheckoutComCardSaves
{
    /// <summary>The prefix every card save reference starts with.</summary>
    private const string Prefix = "hp-card-";

    /// <summary>The number of random bytes behind a reference; 128 bits cannot be guessed.</summary>
    private const int RandomBytes = 16;

    /// <summary>Makes a new reference for one card save session.</summary>
    /// <returns>The reference, at most 50 characters (the hosted page's limit) of lower case hex digits.</returns>
    public static string NewReference()
    {
        return Prefix + Convert.ToHexString(RandomNumberGenerator.GetBytes(RandomBytes)).ToLowerInvariant();
    }

    /// <summary>Tells whether a payment reference is the reference of a card save session.</summary>
    /// <param name="reference">The reference of a payment; may be <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when it was made by <see cref="NewReference"/>.</returns>
    public static bool IsCardSave(string? reference)
    {
        return reference is not null && reference.StartsWith(Prefix, StringComparison.Ordinal);
    }
}
