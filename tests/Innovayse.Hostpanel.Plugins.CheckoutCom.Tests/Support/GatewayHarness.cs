using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Application;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Configuration;
using Microsoft.Extensions.Configuration;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Tests.Support;

/// <summary>A gateway wired to the fake Checkout.com with sandbox-mode settings, ready for one test.</summary>
internal sealed class GatewayHarness
{
    /// <summary>The sandbox secret key every harness is configured with; tests assert it never leaks.</summary>
    public const string SandboxKey = "sk_sbox_SyntheticKeyValue123";

    /// <summary>The production secret key every harness is configured with; tests assert it never leaks.</summary>
    public const string ProductionKey = "sk_SyntheticKeyValue456";

    /// <summary>The host of the sandbox API without an account prefix.</summary>
    public const string SandboxHost = "api.sandbox.checkout.com";

    /// <summary>The host of the production API without an account prefix.</summary>
    public const string ProductionHost = "api.checkout.com";

    /// <summary>Initializes the harness.</summary>
    /// <param name="overrides">Settings to replace; a <see langword="null"/> value removes the setting.</param>
    /// <param name="handler">The handler standing in for Checkout.com; the fake one when not given.</param>
    /// <param name="time">The clock the timeouts run on; the real one when not given.</param>
    public GatewayHarness(
        IReadOnlyDictionary<string, string?>? overrides = null,
        HttpMessageHandler? handler = null,
        TimeProvider? time = null)
    {
        var settings = new Dictionary<string, string?>
        {
            [Key(CheckoutComConfigKeys.SandboxSecretKey)] = SandboxKey,
            [Key(CheckoutComConfigKeys.ProductionSecretKey)] = ProductionKey,
            [Key(CheckoutComConfigKeys.Mode)] = "sandbox",
            [Key(CheckoutComConfigKeys.Currency)] = "EUR",
            [Key(CheckoutComConfigKeys.BillingCountry)] = "GB",
        };
        foreach (var (name, value) in overrides ?? new Dictionary<string, string?>())
        {
            settings[Key(name)] = value;
        }

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var http = new HttpClient(handler ?? Handler);

        // Every paid read asks for the disputes of the payment; unless a test sets up its own answer there are none.
        Handler.Fallback(HttpMethod.Get, "/disputes", System.Net.HttpStatusCode.OK, "{ \"data\": [] }");
        Gateway = new CheckoutComPaymentGateway(configuration, Logger, http, Store, time ?? TimeProvider.System);
    }

    /// <summary>Gets the plugin's own store the gateway keeps the pages of its orders in.</summary>
    public InMemoryPluginStore Store { get; } = new();

    /// <summary>Gets the fake Checkout.com the gateway talks to.</summary>
    public FakeHttpMessageHandler Handler { get; } = new();

    /// <summary>Gets the logger the gateway writes to, which keeps every line.</summary>
    public CapturingLogger<CheckoutComPaymentGateway> Logger { get; } = new();

    /// <summary>Gets the gateway under test.</summary>
    public CheckoutComPaymentGateway Gateway { get; }

    /// <summary>Builds the full configuration key of a setting, the way the SDK base class reads it.</summary>
    /// <param name="name">The setting key.</param>
    /// <returns>The key.</returns>
    private static string Key(string name)
    {
        return $"integration:{CheckoutComPaymentGateway.PluginId}:{name}";
    }
}
