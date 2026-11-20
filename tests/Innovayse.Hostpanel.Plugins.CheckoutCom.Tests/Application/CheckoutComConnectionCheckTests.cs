using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Tests.Application;

/// <summary>
/// The check behind the Test Connection button: an authenticated read of a page that cannot exist, which tells a key
/// Checkout.com refuses (401) from one it accepts (404).
/// </summary>
public sealed class CheckoutComConnectionCheckTests
{
    /// <summary>The path of the page the check asks for.</summary>
    private static readonly string ProbePath = CheckoutComSamples.PagePath("hpp_connection_check");

    /// <summary>A key Checkout.com accepts answers 404 for the page that cannot exist, which is healthy.</summary>
    [Fact]
    public async Task GetStatus_KeyAccepted_IsHealthyAndNamesTheEnvironmentButNoKey()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, ProbePath, HttpStatusCode.NotFound, CheckoutComSamples.Error());

        var report = await harness.Gateway.GetStatusAsync(default);

        Assert.Equal(PluginHealth.Healthy, report.Health);
        Assert.Contains("Sandbox", report.Detail, StringComparison.Ordinal);
        Assert.DoesNotContain(GatewayHarness.SandboxKey, report.Detail, StringComparison.Ordinal);
        var request = Assert.Single(harness.Handler.Requests);
        Assert.Equal("Bearer " + GatewayHarness.SandboxKey, request.Headers["Authorization"]);
    }

    /// <summary>A key Checkout.com refuses is unavailable, and the detail repeats neither the key nor the body.</summary>
    /// <param name="status">The refusing status.</param>
    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task GetStatus_KeyRefused_IsUnavailableWithoutLeaking(HttpStatusCode status)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, ProbePath, status, CheckoutComSamples.Error());

        var report = await harness.Gateway.GetStatusAsync(default);

        Assert.Equal(PluginHealth.Unavailable, report.Health);
        Assert.Contains("rejected the secret key", report.Detail, StringComparison.Ordinal);
        Assert.DoesNotContain(GatewayHarness.SandboxKey, report.Detail, StringComparison.Ordinal);
        Assert.DoesNotContain(CheckoutComSamples.LeakMarker, report.Detail, StringComparison.Ordinal);
    }

    /// <summary>Any other failure is unavailable with the typed message and nothing from the answer.</summary>
    [Fact]
    public async Task GetStatus_AnOutage_IsUnavailable()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get, ProbePath, HttpStatusCode.ServiceUnavailable, CheckoutComSamples.Error());

        var report = await harness.Gateway.GetStatusAsync(default);

        Assert.Equal(PluginHealth.Unavailable, report.Health);
        Assert.Contains("HTTP 503", report.Detail, StringComparison.Ordinal);
        Assert.DoesNotContain(CheckoutComSamples.LeakMarker, report.Detail, StringComparison.Ordinal);
    }

    /// <summary>A missing key is unavailable and names the setting, without a call.</summary>
    [Fact]
    public async Task GetStatus_MissingKey_IsUnavailableAndCallsNothing()
    {
        var harness = new GatewayHarness(
            new Dictionary<string, string?> { [CheckoutComConfigKeys.SandboxSecretKey] = null });

        var report = await harness.Gateway.GetStatusAsync(default);

        Assert.Equal(PluginHealth.Unavailable, report.Health);
        Assert.Contains(CheckoutComConfigKeys.SandboxSecretKey, report.Detail, StringComparison.Ordinal);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>A setting that would stop a payment, such as the billing country, shows here too.</summary>
    [Fact]
    public async Task GetStatus_AnUnusableSetting_IsUnavailableAndCallsNothing()
    {
        var harness = new GatewayHarness(
            new Dictionary<string, string?> { [CheckoutComConfigKeys.BillingCountry] = null });

        var report = await harness.Gateway.GetStatusAsync(default);

        Assert.Equal(PluginHealth.Unavailable, report.Health);
        Assert.Contains(CheckoutComConfigKeys.BillingCountry, report.Detail, StringComparison.Ordinal);
        Assert.Empty(harness.Handler.Requests);
    }
}
