using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Configuration;

/// <summary>
/// Reads and checks the saved settings of the plugin. Every read goes through the one delegate the host's configuration
/// answers, trims the value, and turns a missing or malformed setting into a message that names the setting and never
/// repeats the value it holds.
/// </summary>
internal sealed class CheckoutComSettings
{
    /// <summary>
    /// The currency used until an administrator picks another, so a fresh install charges nothing odd.
    /// </summary>
    private const string DefaultCurrency = "EUR";

    /// <summary>Answers the raw value of a setting key, or <see langword="null"/> when it is not stored.</summary>
    private readonly Func<string, string?> _read;

    /// <summary>Initializes the reader.</summary>
    /// <param name="read">
    /// Answers the raw value of a setting key, or <see langword="null"/> when it is not stored.
    /// </param>
    public CheckoutComSettings(Func<string, string?> read)
    {
        _read = read;
    }

    /// <summary>
    /// Reads the <c>mode</c> setting; an empty one means the sandbox, so a half-configured plugin moves no real money.
    /// </summary>
    /// <returns>The mode.</returns>
    /// <exception cref="InvalidOperationException">The setting holds something other than a known mode.</exception>
    public CheckoutComMode Mode()
    {
        var raw = Optional(CheckoutComConfigKeys.Mode);
        if (raw is null)
        {
            return CheckoutComMode.Sandbox;
        }

        return CheckoutComModes.TryParse(raw, out var mode)
            ? mode
            : throw Invalid(
                CheckoutComConfigKeys.Mode,
                $"must be '{CheckoutComModes.SandboxName}' or '{CheckoutComModes.ProductionName}'");
    }

    /// <summary>Reads the <c>currency</c> setting as the text it was saved as, defaulting to euros.</summary>
    /// <returns>The alphabetic code; it may be one the plugin does not charge in.</returns>
    public string CurrencyAlpha()
    {
        return Optional(CheckoutComConfigKeys.Currency) ?? DefaultCurrency;
    }

    /// <summary>Reads the <c>currency</c> setting and checks that the plugin charges in it.</summary>
    /// <returns>The currency.</returns>
    /// <exception cref="InvalidOperationException">
    /// The setting names a currency the plugin does not charge in.
    /// </exception>
    public CheckoutComCurrency Currency()
    {
        return CheckoutComCurrencies.FromAlpha(CurrencyAlpha())
            ?? throw Invalid(CheckoutComConfigKeys.Currency, "must name a currency this plugin charges in");
    }

    /// <summary>
    /// Tells whether a client for a mode can be built: its secret key is saved and has the shape of that mode's key,
    /// and its account prefix, if one is saved, is a valid prefix. A mode that is not usable is simply not there to
    /// ask, so a setting of the mode that is not in use never makes a call for the mode in use fail.
    /// </summary>
    /// <param name="mode">The mode.</param>
    /// <returns><see langword="true"/> when a client for the mode can be built.</returns>
    public bool CanBuildClient(CheckoutComMode mode)
    {
        var key = Optional(SecretKeySetting(mode));
        var prefix = Optional(AccountPrefixSetting(mode));
        return key is not null
            && CheckoutComApiKeys.Matches(mode, key)
            && (prefix is null || CheckoutComHosts.IsValidAccountPrefix(prefix));
    }

    /// <summary>
    /// Reads the secret key of a mode and checks that it belongs to that mode. A key of the wrong mode is refused here,
    /// before any call; the message names the setting and never the key.
    /// </summary>
    /// <param name="mode">The mode whose key is wanted.</param>
    /// <returns>The trimmed key.</returns>
    /// <exception cref="InvalidOperationException">The key is missing or does not belong to the mode.</exception>
    public string SecretKey(CheckoutComMode mode)
    {
        var setting = SecretKeySetting(mode);
        var key = Optional(setting) ?? throw Required(setting);
        if (!CheckoutComApiKeys.Matches(mode, key))
        {
            var hint = mode == CheckoutComMode.Production
                ? $" and not '{CheckoutComApiKeys.Prefix(CheckoutComMode.Sandbox)}'"
                : string.Empty;
            throw Invalid(setting, $"must be a secret key starting with '{CheckoutComApiKeys.Prefix(mode)}'{hint}");
        }

        return key;
    }

    /// <summary>Reads the key of the webhook action of a mode.</summary>
    /// <param name="mode">The mode.</param>
    /// <returns>The trimmed key, or <see langword="null"/> while none is saved.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="mode"/> is not a defined mode.</exception>
    public string? WebhookSecret(CheckoutComMode mode)
    {
        return Optional(mode switch
        {
            CheckoutComMode.Sandbox => CheckoutComConfigKeys.SandboxWebhookSecret,
            CheckoutComMode.Production => CheckoutComConfigKeys.ProductionWebhookSecret,
            _ => throw CheckoutComModes.Undefined(mode),
        });
    }

    /// <summary>
    /// Gets the address of the API of a mode, behind the account prefix saved for that mode if there is one.
    /// </summary>
    /// <param name="mode">The mode.</param>
    /// <returns>The https base address.</returns>
    /// <exception cref="InvalidOperationException">
    /// The saved account prefix is not made of lower case letters and digits.
    /// </exception>
    public Uri BaseAddress(CheckoutComMode mode)
    {
        var setting = AccountPrefixSetting(mode);
        var prefix = Optional(setting);
        if (prefix is not null && !CheckoutComHosts.IsValidAccountPrefix(prefix))
        {
            throw Invalid(setting, "must be lower case letters and digits only");
        }

        return CheckoutComHosts.ApiBaseAddress(mode, prefix);
    }

    /// <summary>Reads the account settings that go into every payment page request.</summary>
    /// <returns>
    /// The billing country in capitals, the processing channel, which is optional, and the payment method lists, which
    /// are optional too.
    /// </returns>
    /// <exception cref="InvalidOperationException">
    /// The billing country is missing or is not a two letter code, the processing channel is not an id, or a payment
    /// method list holds something that is not an id.
    /// </exception>
    public CheckoutComPageSettings PageSettings()
    {
        var country = Optional(CheckoutComConfigKeys.BillingCountry)
            ?? throw Required(CheckoutComConfigKeys.BillingCountry);
        if (!CheckoutComCountries.IsAlpha2(country))
        {
            throw Invalid(CheckoutComConfigKeys.BillingCountry, "must be a two letter country code");
        }

        var channel = Optional(CheckoutComConfigKeys.ProcessingChannelId);
        if (channel is not null && !CheckoutComProcessingChannels.IsValid(channel))
        {
            throw Invalid(
                CheckoutComConfigKeys.ProcessingChannelId,
                "must be a processing channel id starting with 'pc_'");
        }

        return new CheckoutComPageSettings(
            country.ToUpperInvariant(),
            channel,
            PaymentMethods(CheckoutComConfigKeys.AllowedPaymentMethods),
            PaymentMethods(CheckoutComConfigKeys.DisabledPaymentMethods));
    }

    /// <summary>Reads a payment method list setting.</summary>
    /// <param name="setting">The setting key.</param>
    /// <returns>The ids; empty while the setting is empty.</returns>
    /// <exception cref="InvalidOperationException">The setting holds something that is not a list of ids.</exception>
    private IReadOnlyList<string> PaymentMethods(string setting)
    {
        return CheckoutComPaymentMethods.TryParse(Optional(setting), out var methods)
            ? methods
            : throw Invalid(setting, "must be lower case payment method ids separated by commas, such as 'card,ideal'");
    }

    /// <summary>Gets the setting key that holds the secret key of a mode.</summary>
    /// <param name="mode">The mode.</param>
    /// <returns>The setting key.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="mode"/> is not a defined mode.</exception>
    private static string SecretKeySetting(CheckoutComMode mode)
    {
        return mode switch
        {
            CheckoutComMode.Sandbox => CheckoutComConfigKeys.SandboxSecretKey,
            CheckoutComMode.Production => CheckoutComConfigKeys.ProductionSecretKey,
            _ => throw CheckoutComModes.Undefined(mode),
        };
    }

    /// <summary>Gets the setting key that holds the account prefix of a mode.</summary>
    /// <param name="mode">The mode.</param>
    /// <returns>The setting key.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="mode"/> is not a defined mode.</exception>
    private static string AccountPrefixSetting(CheckoutComMode mode)
    {
        return mode switch
        {
            CheckoutComMode.Sandbox => CheckoutComConfigKeys.SandboxAccountPrefix,
            CheckoutComMode.Production => CheckoutComConfigKeys.ProductionAccountPrefix,
            _ => throw CheckoutComModes.Undefined(mode),
        };
    }

    /// <summary>Builds the error for a setting that is missing.</summary>
    /// <param name="setting">The setting key.</param>
    /// <returns>The exception to throw.</returns>
    private static InvalidOperationException Required(string setting)
    {
        return new InvalidOperationException($"Checkout.com: '{setting}' setting is required.");
    }

    /// <summary>Builds the error for a setting that does not hold what it must.</summary>
    /// <param name="setting">The setting key.</param>
    /// <param name="rule">What the setting must be, as a clause; it never holds the saved value.</param>
    /// <returns>The exception to throw.</returns>
    private static InvalidOperationException Invalid(string setting, string rule)
    {
        return new InvalidOperationException($"Checkout.com: the '{setting}' setting {rule}.");
    }

    /// <summary>Reads a setting, trimmed.</summary>
    /// <param name="key">The setting key.</param>
    /// <returns>The trimmed value, or <see langword="null"/> when the setting is empty.</returns>
    private string? Optional(string key)
    {
        var value = _read(key)?.Trim();
        return string.IsNullOrEmpty(value) ? null : value;
    }
}
