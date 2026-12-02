using System.Security.Cryptography;
using System.Text;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;

/// <summary>
/// Checks the signature of a Checkout.com webhook delivery: the hex HMAC of the raw request body, keyed with the key
/// set in the webhook action of the workflow, sent in the <c>Cko-Signature</c> header. Checkout.com's documentation
/// (https://www.checkout.com/docs/developer-resources/event-notifications/receive-webhooks) says the digest is a
/// hex-encoded HMAC of the payload but does not name the hash; its sample code and every published verifier use
/// HMAC-SHA256, which is what this checks.
/// </summary>
internal static class CheckoutComWebhookSignature
{
    /// <summary>The name of the request header that carries the signature.</summary>
    public const string HeaderName = "Cko-Signature";

    /// <summary>Tells whether a signature is the one the key makes for a body.</summary>
    /// <param name="body">The raw request body, exactly as it was received.</param>
    /// <param name="signature">The signature header value; may be <see langword="null"/>.</param>
    /// <param name="secret">The key of the webhook action.</param>
    /// <returns>
    /// <see langword="true"/> only when the signature equals the expected one, whatever the case of its hex digits. The
    /// comparison takes the same time whatever the signature holds, so a sender learns nothing from how long a refusal
    /// takes.
    /// </returns>
    public static bool Matches(ReadOnlySpan<byte> body, string? signature, string secret)
    {
        if (string.IsNullOrWhiteSpace(signature))
        {
            return false;
        }

        var expected = Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), body));
        var given = Encoding.ASCII.GetBytes(signature.Trim().ToUpperInvariant());
        return CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(expected), given);
    }
}
