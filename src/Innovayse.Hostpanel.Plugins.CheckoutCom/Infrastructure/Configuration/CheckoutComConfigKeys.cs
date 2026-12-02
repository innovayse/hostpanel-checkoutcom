namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Configuration;

/// <summary>The setting keys of this plugin, exactly as <c>plugin.json</c> declares them.</summary>
internal static class CheckoutComConfigKeys
{
    /// <summary>The mode, <c>sandbox</c> or <c>production</c>.</summary>
    public const string Mode = "mode";

    /// <summary>The sandbox secret key, used in sandbox mode; stored encrypted by the host.</summary>
    public const string SandboxSecretKey = "sandbox_secret_key";

    /// <summary>The production secret key, used in production mode; stored encrypted by the host.</summary>
    public const string ProductionSecretKey = "production_secret_key";

    /// <summary>The key of the webhook action of the sandbox workflow, used in sandbox mode; stored encrypted by the host.</summary>
    public const string SandboxWebhookSecret = "sandbox_webhook_secret";

    /// <summary>The key of the webhook action of the production workflow, used in production mode; stored encrypted by the host.</summary>
    public const string ProductionWebhookSecret = "production_webhook_secret";

    /// <summary>The alphabetic ISO 4217 currency the plugin charges in.</summary>
    public const string Currency = "currency";

    /// <summary>The account prefix of the sandbox API host; optional.</summary>
    public const string SandboxAccountPrefix = "sandbox_account_prefix";

    /// <summary>The account prefix of the production API host; optional.</summary>
    public const string ProductionAccountPrefix = "production_account_prefix";

    /// <summary>The processing channel id sent with every payment page; optional.</summary>
    public const string ProcessingChannelId = "processing_channel_id";

    /// <summary>The ISO 3166-1 alpha-2 billing country sent for a payer the host knows no country for.</summary>
    public const string BillingCountry = "billing_country";

    /// <summary>The payment method ids the page may offer, separated by commas; optional.</summary>
    public const string AllowedPaymentMethods = "allowed_payment_methods";

    /// <summary>The payment method ids the page must not offer, separated by commas; optional.</summary>
    public const string DisabledPaymentMethods = "disabled_payment_methods";
}
