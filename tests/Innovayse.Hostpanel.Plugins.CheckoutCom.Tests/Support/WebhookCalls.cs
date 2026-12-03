using System.Security.Cryptography;
using System.Text;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Host;
using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Tests.Support;

/// <summary>Builds the webhook deliveries the tests send to the plugin.</summary>
internal static class WebhookCalls
{
    /// <summary>The key of the webhook action the tests configure and sign with.</summary>
    public const string Secret = "synthetic-webhook-key";

    /// <summary>
    /// A payment event as Checkout.com documents it, reduced to the members the plugin reads
    /// (https://www.checkout.com/docs/developer-resources/webhooks/webhook-event-types/payment_approved).
    /// </summary>
    /// <param name="type">The event type.</param>
    /// <param name="reference">The reference of the payment.</param>
    /// <returns>The body text.</returns>
    public static string PaymentEvent(string type, string reference)
    {
        return "{\"id\":\"evt_synthetic\",\"type\":\"" + type + "\",\"version\":\"1.0.29\","
            + "\"created_on\":\"2023-05-22T11:56:04.8821546Z\",\"data\":{\"id\":\"pay_synthetic_1\","
            + "\"action_id\":\"act_synthetic\",\"reference\":\"" + reference + "\",\"amount\":1050,\"currency\":\"EUR\"}}";
    }

    /// <summary>A dispute event, reduced to the members the plugin reads.</summary>
    /// <param name="type">The event type.</param>
    /// <param name="paymentReference">The reference of the payment the dispute is on.</param>
    /// <returns>The body text.</returns>
    public static string DisputeEvent(string type, string paymentReference)
    {
        return "{\"id\":\"evt_synthetic\",\"type\":\"" + type + "\",\"data\":{\"id\":\"dsp_synthetic\","
            + "\"payment_id\":\"pay_synthetic_1\",\"payment_reference\":\"" + paymentReference + "\"}}";
    }

    /// <summary>Signs a body the way Checkout.com does.</summary>
    /// <param name="body">The body text.</param>
    /// <param name="secret">The key to sign with.</param>
    /// <returns>The lower case hex of the HMAC-SHA256 of the body.</returns>
    public static string Sign(string body, string secret)
    {
        return Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(body)))
            .ToLowerInvariant();
    }

    /// <summary>Builds the callback the host would forward.</summary>
    /// <param name="body">The body text.</param>
    /// <param name="signature">The signature header value, or <see langword="null"/> for none.</param>
    /// <param name="host">The host API of the call.</param>
    /// <returns>The call.</returns>
    public static PluginCall Call(string body, string? signature, IPluginHostApi host)
    {
        var headers = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        if (signature is not null)
        {
            // A lower case name: the plugin must find the header whatever the host's case.
            headers[CheckoutComWebhookSignature.HeaderName.ToLowerInvariant()] = [signature];
        }

        return new PluginCall
        {
            Area = PluginArea.Callback,
            Method = PluginRouteMethod.Post,
            Route = "/webhook",
            Language = "en",
            Caller = new PluginCaller { UserRef = "callback" },
            Host = host,
            Store = new InMemoryPluginStore(),
            Headers = headers,
            Body = Encoding.UTF8.GetBytes(body),
            ContentType = "application/json",
        };
    }
}
