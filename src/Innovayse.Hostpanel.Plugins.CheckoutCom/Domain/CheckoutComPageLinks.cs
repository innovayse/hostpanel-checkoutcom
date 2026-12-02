using System.Security.Cryptography;
using System.Text;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;

/// <summary>
/// Names the entry of the plugin's own store that remembers which page was created for an order number. A payment
/// event names the order number (the page's reference) but not the page, so the entry is how the webhook finds the
/// page id the host knows the order by.
/// </summary>
internal static class CheckoutComPageLinks
{
    /// <summary>The prefix of every entry, so the entries of this plugin are recognisable in the store.</summary>
    private const string Prefix = "page:";

    /// <summary>
    /// Builds the store key of an order number in one mode. The order number is digested whole, because a store key
    /// may only hold letters, digits and a few signs and is at most 200 characters long, and the mode is part of it so
    /// a sandbox order never answers for a production one.
    /// </summary>
    /// <param name="mode">The mode the page was created in.</param>
    /// <param name="orderNumber">The host's order number.</param>
    /// <returns>The key.</returns>
    /// <exception cref="ArgumentException"><paramref name="orderNumber"/> is null, empty or white space.</exception>
    public static string StoreKey(CheckoutComMode mode, string orderNumber)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(orderNumber);
        var digest = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(orderNumber)));
        return Prefix + CheckoutComModes.Name(mode) + ":" + digest.TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}
