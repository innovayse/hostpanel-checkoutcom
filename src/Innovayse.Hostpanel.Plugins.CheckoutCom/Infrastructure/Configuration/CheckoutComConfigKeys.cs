namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Configuration;

/// <summary>The setting keys of this plugin, exactly as <c>plugin.json</c> declares them.</summary>
internal static class CheckoutComConfigKeys
{
    /// <summary>The mode, <c>sandbox</c> or <c>production</c>.</summary>
    public const string Mode = "mode";

    /// <summary>The Checkout.com sandbox secret key, used in sandbox mode; stored encrypted by the host.</summary>
    public const string SandboxSecretKey = "sandbox_secret_key";

    /// <summary>The Checkout.com production secret key, used in production mode; stored encrypted by the host.</summary>
    public const string ProductionSecretKey = "production_secret_key";

    /// <summary>The alphabetic ISO 4217 currency the plugin charges in.</summary>
    public const string Currency = "currency";

    /// <summary>The account prefix Checkout.com gave the account, put in front of the API host; optional.</summary>
    public const string AccountPrefix = "account_prefix";

    /// <summary>The processing channel id sent with every payment page; optional.</summary>
    public const string ProcessingChannelId = "processing_channel_id";

    /// <summary>The ISO 3166-1 alpha-2 billing country sent with every payment page; optional.</summary>
    public const string BillingCountry = "billing_country";
}
