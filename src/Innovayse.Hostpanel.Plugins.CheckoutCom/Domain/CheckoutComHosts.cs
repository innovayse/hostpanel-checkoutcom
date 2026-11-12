using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;

/// <summary>Knows the hosts of Checkout.com, so a plugin never calls or redirects a payer to a foreign one.</summary>
internal static class CheckoutComHosts
{
    /// <summary>The registrable domain every Checkout.com address lives under.</summary>
    private const string Domain = "checkout.com";

    /// <summary>The suffix every subdomain of the registrable domain ends with.</summary>
    private const string SubdomainSuffix = "." + Domain;

    /// <summary>The host of the sandbox API without an account prefix.</summary>
    private const string SandboxApiHost = "api.sandbox." + Domain;

    /// <summary>The host of the production API without an account prefix.</summary>
    private const string ProductionApiHost = "api." + Domain;

    /// <summary>The longest account prefix accepted; Checkout.com's own prefixes are eight characters.</summary>
    private const int MaxAccountPrefixLength = 32;

    /// <summary>
    /// Tells whether an account prefix is safe to put in front of the API host: lower case letters and digits only.
    /// </summary>
    /// <param name="prefix">The prefix as saved.</param>
    /// <returns>
    /// <see langword="true"/> for 1 to 32 lower case ASCII letters or digits, which cannot change the host.
    /// </returns>
    public static bool IsValidAccountPrefix(string prefix)
    {
        return prefix.Length is > 0 and <= MaxAccountPrefixLength
            && prefix.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c));
    }

    /// <summary>Gets the address of the API of one environment.</summary>
    /// <param name="mode">The environment.</param>
    /// <param name="accountPrefix">
    /// The prefix of the account in that environment, or <see langword="null"/> for the shared host.
    /// </param>
    /// <returns>The https base address.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="mode"/> is not a defined mode.</exception>
    /// <exception cref="ArgumentException"><paramref name="accountPrefix"/> is not a valid prefix.</exception>
    public static Uri ApiBaseAddress(CheckoutComMode mode, string? accountPrefix)
    {
        var host = mode switch
        {
            CheckoutComMode.Sandbox => SandboxApiHost,
            CheckoutComMode.Production => ProductionApiHost,
            _ => throw CheckoutComModes.Undefined(mode),
        };
        if (accountPrefix is null)
        {
            return new Uri($"{Uri.UriSchemeHttps}://{host}");
        }

        if (!IsValidAccountPrefix(accountPrefix))
        {
            throw new ArgumentException(
                "The account prefix must be lower case letters and digits.",
                nameof(accountPrefix));
        }

        return new Uri($"{Uri.UriSchemeHttps}://{accountPrefix}.{host}");
    }

    /// <summary>
    /// Tells whether an address is an <c>https</c> URL on <c>checkout.com</c> or one of its subdomains.
    /// </summary>
    /// <param name="url">The address to check; may be <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when it is a Checkout.com https address.</returns>
    public static bool IsCheckoutHttpsUrl(string? url)
    {
        return Uri.TryCreate(url, UriKind.Absolute, out var uri)
            && uri.Scheme == Uri.UriSchemeHttps
            && (uri.Host.Equals(Domain, StringComparison.OrdinalIgnoreCase)
                || uri.Host.EndsWith(SubdomainSuffix, StringComparison.OrdinalIgnoreCase));
    }
}
