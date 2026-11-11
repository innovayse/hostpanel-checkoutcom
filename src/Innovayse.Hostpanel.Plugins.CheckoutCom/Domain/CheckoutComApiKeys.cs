using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;

/// <summary>
/// The shape of Checkout.com secret keys: a sandbox key starts with <c>sk_sbox_</c> and a production key with
/// <c>sk_</c> without the sandbox marker. A public key (<c>pk_</c>) is no secret key and fits neither mode.
/// </summary>
internal static class CheckoutComApiKeys
{
    /// <summary>The prefix of a sandbox secret key.</summary>
    private const string SandboxPrefix = "sk_sbox_";

    /// <summary>The prefix of a production secret key.</summary>
    private const string ProductionPrefix = "sk_";

    /// <summary>Gets the prefix a key of a mode starts with.</summary>
    /// <param name="mode">The mode.</param>
    /// <returns>The prefix.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="mode"/> is not a defined mode.</exception>
    public static string Prefix(CheckoutComMode mode)
    {
        return mode switch
        {
            CheckoutComMode.Sandbox => SandboxPrefix,
            CheckoutComMode.Production => ProductionPrefix,
            _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown Checkout.com mode."),
        };
    }

    /// <summary>
    /// Tells whether a key belongs to a mode. A production key in sandbox mode, or the other way round, is a mistake
    /// that would send real money through a payment meant as a test, so it is refused before any call.
    /// </summary>
    /// <param name="mode">The mode.</param>
    /// <param name="key">The secret key; never written to a log or a message.</param>
    /// <returns>
    /// <see langword="true"/> when the key starts with the prefix of the mode and has something after it; a
    /// production key must also not carry the sandbox marker.
    /// </returns>
    public static bool Matches(CheckoutComMode mode, string key)
    {
        var prefix = Prefix(mode);
        if (key.Length <= prefix.Length || !key.StartsWith(prefix, StringComparison.Ordinal))
        {
            return false;
        }

        return mode == CheckoutComMode.Sandbox || !key.StartsWith(SandboxPrefix, StringComparison.Ordinal);
    }
}
