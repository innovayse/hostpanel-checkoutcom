using System.Buffers.Binary;
using System.Text.Json;
using System.Text.Json.Serialization;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Lifecycle;
using Hostpanel.Sdk.Plugins.Manifest;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Application;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Tests;

/// <summary>The shipped <c>plugin.json</c>: it must read as the SDK's manifest and agree with the code.</summary>
public sealed class PluginManifestTests
{
    /// <summary>The eight bytes every PNG file starts with.</summary>
    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>
    /// Reads the manifest the way the SDK types describe it: camelCase names, enum names in any case.
    /// </summary>
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>Loads the manifest copied next to the test assembly.</summary>
    /// <returns>The manifest.</returns>
    private static PluginManifest Load()
    {
        var text = File.ReadAllText(RepositoryFiles.BuiltManifestPath());
        return JsonSerializer.Deserialize<PluginManifest>(text, Options)
            ?? throw new InvalidOperationException("The manifest is empty.");
    }

    /// <summary>
    /// The manifest declares version 2, a payment plugin, and the id the code reads its settings under.
    /// </summary>
    [Fact]
    public void Manifest_DeclaresAV2PaymentPlugin()
    {
        var manifest = Load();

        Assert.Equal(2, manifest.ManifestVersion);
        Assert.Equal(PluginType.Payment, manifest.Type);
        Assert.Equal(CheckoutComPaymentGateway.PluginId, manifest.Id);
        Assert.Matches("^[a-z0-9-]{1,64}$", manifest.Id);
        Assert.Equal("1.0", manifest.SdkVersion);
        Assert.True(manifest.ShowInIntegrations);
    }

    /// <summary>
    /// The manifest declares the endpoints capability and one public POST callback, <c>/webhook</c>, and no client or
    /// admin routes; the gateway implements the endpoint interface that route needs.
    /// </summary>
    [Fact]
    public void Manifest_DeclaresTheWebhookCallbackOnly()
    {
        var manifest = Load();

        Assert.Equal(new[] { PluginCapabilities.Endpoints, PluginCapabilities.StoredCredentials }, manifest.Capabilities.ToArray());
        var callback = Assert.Single(manifest.Api.Callbacks);
        Assert.Equal(PluginRouteMethod.Post, callback.Method);
        Assert.Equal("/webhook", callback.Path);
        Assert.Null(callback.Permission);
        Assert.Empty(manifest.Api.CallbackProblems());
        Assert.Empty(manifest.Api.Client);
        Assert.Empty(manifest.Api.Admin);
        Assert.True(typeof(IPluginEndpoints).IsAssignableFrom(typeof(CheckoutComPaymentGateway)));
    }

    /// <summary>The gateway claims no cancel capability: a payments page nobody pays lapses by itself.</summary>
    [Fact]
    public void Gateway_IsNotAPaymentCancelPlugin()
    {
        Assert.False(typeof(IPaymentCancelPlugin).IsAssignableFrom(typeof(CheckoutComPaymentGateway)));
    }

    /// <summary>The plugin compiles against the SDK major the host requires.</summary>
    [Fact]
    public void Plugin_IsBuiltAgainstSdkThree()
    {
        var references = typeof(CheckoutComPaymentGateway).Assembly.GetReferencedAssemblies();
        var sdk = references.Single(name => name.Name == "Hostpanel.Sdk");

        Assert.Equal(3, sdk.Version?.Major);
    }

    /// <summary>The entry point names the gateway class, and that class implements the payment contract.</summary>
    [Fact]
    public void Manifest_EntryPointIsThePaymentGateway()
    {
        var manifest = Load();

        var type = typeof(CheckoutComPaymentGateway).Assembly.GetType(manifest.EntryPoint);

        Assert.Equal(typeof(CheckoutComPaymentGateway), type);
        Assert.True(typeof(IPaymentPlugin).IsAssignableFrom(type));
    }

    /// <summary>The manifest version equals the assembly version, so a release cannot ship a stale manifest.</summary>
    [Fact]
    public void Manifest_VersionMatchesTheAssembly()
    {
        var assemblyVersion = typeof(CheckoutComPaymentGateway).Assembly.GetName().Version
            ?? throw new InvalidOperationException("The assembly has no version.");
        var expected = new Version(assemblyVersion.Major, assemblyVersion.Minor, assemblyVersion.Build);

        Assert.Equal(Version.Parse(Load().Version), expected);
    }

    /// <summary>
    /// The settings are typed: keys are secrets, the mode is a select, the billing country is required.
    /// </summary>
    [Fact]
    public void Manifest_DeclaresTypedSettings()
    {
        var settings = Load().GetSettings().ToDictionary(s => s.Key);

        Assert.Equal(PluginSettingType.Secret, settings[CheckoutComConfigKeys.SandboxSecretKey].Type);
        Assert.False(settings[CheckoutComConfigKeys.SandboxSecretKey].Required);
        Assert.Equal(PluginSettingType.Secret, settings[CheckoutComConfigKeys.ProductionSecretKey].Type);
        Assert.False(settings[CheckoutComConfigKeys.ProductionSecretKey].Required);

        var mode = settings[CheckoutComConfigKeys.Mode];
        Assert.Equal(PluginSettingType.Select, mode.Type);
        Assert.True(mode.Required);
        Assert.Equal(new[] { "sandbox", "production" }, mode.Options.Select(o => o.Value).ToArray());
        Assert.Equal("sandbox", mode.Default);

        Assert.Equal(PluginSettingType.Select, settings[CheckoutComConfigKeys.Currency].Type);
        Assert.Equal(PluginSettingType.Text, settings[CheckoutComConfigKeys.BillingCountry].Type);
        Assert.True(settings[CheckoutComConfigKeys.BillingCountry].Required);
        var optional = new[]
        {
            CheckoutComConfigKeys.SandboxAccountPrefix,
            CheckoutComConfigKeys.ProductionAccountPrefix,
            CheckoutComConfigKeys.ProcessingChannelId,
            CheckoutComConfigKeys.AllowedPaymentMethods,
            CheckoutComConfigKeys.DisabledPaymentMethods,
        };
        foreach (var key in optional)
        {
            Assert.Equal(PluginSettingType.Text, settings[key].Type);
            Assert.False(settings[key].Required);
        }
    }

    /// <summary>Every setting key the code reads is declared, and nothing is declared that the code ignores.</summary>
    [Fact]
    public void Manifest_DeclaresExactlyTheKeysTheCodeReads()
    {
        var declared = Load().GetSettings().Select(s => s.Key).OrderBy(k => k, StringComparer.Ordinal).ToArray();
        var read = new[]
        {
            CheckoutComConfigKeys.Mode,
            CheckoutComConfigKeys.SandboxSecretKey,
            CheckoutComConfigKeys.ProductionSecretKey,
            CheckoutComConfigKeys.SandboxWebhookSecret,
            CheckoutComConfigKeys.ProductionWebhookSecret,
            CheckoutComConfigKeys.Currency,
            CheckoutComConfigKeys.SandboxAccountPrefix,
            CheckoutComConfigKeys.ProductionAccountPrefix,
            CheckoutComConfigKeys.ProcessingChannelId,
            CheckoutComConfigKeys.BillingCountry,
            CheckoutComConfigKeys.AllowedPaymentMethods,
            CheckoutComConfigKeys.DisabledPaymentMethods,
        }.OrderBy(k => k, StringComparer.Ordinal).ToArray();

        Assert.Equal(read, declared);
    }

    /// <summary>
    /// Every currency the select offers is one the plugin knows, none twice, and the default is offered.
    /// </summary>
    [Fact]
    public void Manifest_OffersOnlyCurrenciesThePluginKnows()
    {
        var currency = Load().GetSettings().Single(s => s.Key == CheckoutComConfigKeys.Currency);
        var offered = currency.Options.Select(o => o.Value).ToList();

        Assert.Equal(offered.Count, offered.Distinct().Count());
        Assert.All(offered, alpha => Assert.NotNull(CheckoutComCurrencies.FromAlpha(alpha)));
        Assert.Contains(currency.Default, offered);
    }

    /// <summary>The select defaults are real options.</summary>
    [Fact]
    public void Manifest_SelectDefaultsAreOptions()
    {
        foreach (var setting in Load().GetSettings().Where(s => s.Type == PluginSettingType.Select))
        {
            Assert.Contains(setting.Default, setting.Options.Select(o => o.Value));
        }
    }

    /// <summary>English, Russian and Armenian define the same keys, none of them empty.</summary>
    [Fact]
    public void Manifest_DefinesTheSameTextKeysInEveryLanguage()
    {
        var locales = Load().Locales;

        Assert.Equal(new[] { "en", "hy", "ru" }, locales.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray());
        foreach (var (name, texts) in locales)
        {
            var expected = locales["en"].Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray();
            Assert.Equal(expected, texts.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray());
            Assert.All(
                texts.Values,
                text => Assert.False(string.IsNullOrWhiteSpace(text), $"A text of {name} is empty."));
        }
    }

    /// <summary>Every label and description of a setting is a text key that exists in the English locale.</summary>
    [Fact]
    public void Manifest_SettingTextsAreKeysOfTheEnglishLocale()
    {
        var manifest = Load();

        foreach (var setting in manifest.GetSettings())
        {
            Assert.Contains(setting.Label, manifest.Locales["en"].Keys);
            Assert.NotNull(setting.Description);
            Assert.Contains(setting.Description, manifest.Locales["en"].Keys);
        }
    }

    /// <summary>The help of the billing country says it is required, and the prefix help says it is optional.</summary>
    [Fact]
    public void Manifest_HelpTextsStateWhatIsRequired()
    {
        var english = Load().Locales["en"];

        Assert.DoesNotContain("Optional", english["setting.billingCountry.help"], StringComparison.Ordinal);
        Assert.StartsWith("Optional", english["setting.sandboxAccountPrefix.help"], StringComparison.Ordinal);
        Assert.StartsWith("Optional", english["setting.productionAccountPrefix.help"], StringComparison.Ordinal);
        Assert.StartsWith("Optional", english["setting.processingChannelId.help"], StringComparison.Ordinal);
    }

    /// <summary>The manifest declares no external origin: the payer is redirected, and nothing is framed.</summary>
    [Fact]
    public void Manifest_DeclaresNoExternalOrigins()
    {
        Assert.Empty(Load().ExternalOrigins);
    }

    /// <summary>
    /// The manifest names an icon inside the package and a hex colour for the fallback block, and the icon file ships
    /// and is Checkout.com's official app icon: a square PNG (the PNG signature and an <c>IHDR</c> chunk with equal
    /// sides of at least 32 pixels) of at most 256 KiB, so it stays readable at small sizes and on dark backgrounds,
    /// never a wide wordmark.
    /// </summary>
    [Fact]
    public void Manifest_IconIsTheOfficialSquarePngAppIconInsideThePackage()
    {
        using var manifest = JsonDocument.Parse(File.ReadAllText(RepositoryFiles.BuiltManifestPath()));
        var icon = manifest.RootElement.GetProperty("icon").GetString() ?? string.Empty;

        Assert.Equal("assets/icon.png", icon);
        Assert.Matches("^#[0-9a-fA-F]{6}$", manifest.RootElement.GetProperty("color").GetString() ?? string.Empty);

        var path = Path.Combine(AppContext.BaseDirectory, icon);
        Assert.True(File.Exists(path), "The icon named by plugin.json must ship beside the manifest.");

        var bytes = File.ReadAllBytes(path);
        Assert.True(bytes.AsSpan().StartsWith(PngSignature), "The icon must be a PNG.");
        Assert.True(bytes.Length <= 256 * 1024, "The icon may be at most 256 KiB.");

        // The IHDR chunk follows the signature; its width and height are big-endian integers at bytes 16 to 23.
        var width = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(16, 4));
        var height = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(20, 4));
        Assert.Equal(width, height);
        Assert.True(width >= 32, "The icon must be at least 32 pixels on a side.");
    }

    /// <summary>The gateway reports its health, so the Test Connection button makes a real call.</summary>
    [Fact]
    public void Gateway_IsAStatusPlugin()
    {
        Assert.True(typeof(IPluginStatus).IsAssignableFrom(typeof(CheckoutComPaymentGateway)));
    }

    /// <summary>
    /// The labels of the select options are keys of the locales, so a Russian or Armenian administrator reads them in
    /// their language.
    /// </summary>
    [Fact]
    public void Manifest_OptionLabelsAreLocaleKeys()
    {
        var manifest = Load();

        var mode = manifest.GetSettings().Single(s => s.Key == CheckoutComConfigKeys.Mode);
        foreach (var option in mode.Options)
        {
            foreach (var locale in manifest.Locales.Values)
            {
                Assert.Contains(option.Label, locale.Keys);
            }
        }
    }
}
