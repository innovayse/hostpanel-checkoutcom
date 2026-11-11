using System.Security.Cryptography;
using System.Text;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;

/// <summary>
/// Builds the id a refund is sent under. The one text is both the <c>Cko-Idempotency-Key</c> that makes a repeated call a
/// no-op at Checkout.com and the reference stored on the refund action, which is how a retry finds an earlier refund after
/// Checkout.com has forgotten the key.
/// </summary>
internal static class CheckoutComRequestIds
{
    /// <summary>The prefix of every id, so a refund made by this plugin is recognisable in the dashboard.</summary>
    private const string Prefix = "hp-";

    /// <summary>
    /// Builds the id of a refund from the host's stable refund id. The host reuses the id on every retry of one refund and
    /// gives another refund another id, so a retry gets the same id. The id is digested whole, never cut, so two ids that
    /// share a beginning stay two operations; the text is 46 characters, within the 50 a reference may hold.
    /// </summary>
    /// <param name="refundId">The host's refund id, opaque ASCII of at most 64 characters.</param>
    /// <returns>The id.</returns>
    /// <exception cref="ArgumentException"><paramref name="refundId"/> is null, empty or white space.</exception>
    public static string ForRefund(string refundId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(refundId);
        return Prefix + Digest(refundId);
    }

    /// <summary>Builds an id for one refund. It is new on every call: two refunds of the same amount are both legitimate.</summary>
    /// <returns>The id.</returns>
    public static string ForRefund()
    {
        return Prefix + Digest(Guid.NewGuid().ToString("N"));
    }

    /// <summary>Hashes a text to URL-safe base64 without padding.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The 43 character SHA-256 digest.</returns>
    private static string Digest(string text)
    {
        return Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(text)))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }
}
