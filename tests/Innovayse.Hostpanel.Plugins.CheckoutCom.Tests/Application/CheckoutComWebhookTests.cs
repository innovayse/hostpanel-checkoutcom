using System.Text;
using Hostpanel.Sdk.Plugins.Endpoints;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Tests.Application;

/// <summary>The webhook: who it accepts, what it asks the host to read and what it never does.</summary>
public sealed class CheckoutComWebhookTests
{
    /// <summary>The order number the tests create pages for.</summary>
    private const string OrderNumber = "INV-1001";

    /// <summary>A harness whose sandbox webhook key is the test key.</summary>
    /// <returns>The harness.</returns>
    private static GatewayHarness Harness()
    {
        return new GatewayHarness(new Dictionary<string, string?>
        {
            [CheckoutComConfigKeys.SandboxWebhookSecret] = WebhookCalls.Secret,
        });
    }

    /// <summary>Remembers the page of the test order, as a created payment does.</summary>
    /// <param name="harness">The harness.</param>
    /// <returns>A task that completes when the page is remembered.</returns>
    private static async Task RememberPageAsync(GatewayHarness harness)
    {
        await harness.Store.SetAsync(
            CheckoutComPageLinks.StoreKey(CheckoutComMode.Sandbox, OrderNumber), CheckoutComSamples.PageId, default);
    }

    /// <summary>Reads the text an answer carries.</summary>
    /// <param name="reply">The reply.</param>
    /// <returns>The body text.</returns>
    private static string TextOf(PluginReply reply)
    {
        return Encoding.UTF8.GetString(reply.RawBody.Span);
    }

    /// <summary>A signed payment event for a known order asks the host to read the page, and nothing else.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_SignedPaymentEvent_AsksTheHostToReadThePage()
    {
        var harness = Harness();
        await RememberPageAsync(harness);
        var host = new RecordingPaymentHostApi();
        var body = WebhookCalls.PaymentEvent("payment_approved", OrderNumber);

        var reply = await harness.Gateway.HandleAsync(
            WebhookCalls.Call(body, WebhookCalls.Sign(body, WebhookCalls.Secret), host), default);

        Assert.Equal(200, reply.Status);
        Assert.Equal(new[] { CheckoutComSamples.PageId }, host.Requested.ToArray());
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>The signature is read whatever the case of its hex digits.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_UpperCaseSignature_IsAccepted()
    {
        var harness = Harness();
        await RememberPageAsync(harness);
        var host = new RecordingPaymentHostApi();
        var body = WebhookCalls.PaymentEvent("payment_captured", OrderNumber);

        var reply = await harness.Gateway.HandleAsync(
            WebhookCalls.Call(body, WebhookCalls.Sign(body, WebhookCalls.Secret).ToUpperInvariant(), host), default);

        Assert.Equal(200, reply.Status);
        Assert.Single(host.Requested);
    }

    /// <summary>The same delivery twice is accepted twice and asks for the same read, which the host may repeat.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_RepeatedDelivery_IsAcceptedEachTimeAndOnlyAsksForTheSameRead()
    {
        var harness = Harness();
        await RememberPageAsync(harness);
        var host = new RecordingPaymentHostApi();
        var body = WebhookCalls.PaymentEvent("payment_approved", OrderNumber);
        var signature = WebhookCalls.Sign(body, WebhookCalls.Secret);

        var first = await harness.Gateway.HandleAsync(WebhookCalls.Call(body, signature, host), default);
        var second = await harness.Gateway.HandleAsync(WebhookCalls.Call(body, signature, host), default);

        Assert.Equal(200, first.Status);
        Assert.Equal(200, second.Status);
        Assert.All(host.Requested, id => Assert.Equal(CheckoutComSamples.PageId, id));
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>A signed event for an order the plugin has no page for is acknowledged and nothing is read.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_UnknownReference_IsAcknowledgedWithoutARead()
    {
        var harness = Harness();
        var host = new RecordingPaymentHostApi();
        var body = WebhookCalls.PaymentEvent("payment_approved", "INV-9999");

        var reply = await harness.Gateway.HandleAsync(
            WebhookCalls.Call(body, WebhookCalls.Sign(body, WebhookCalls.Secret), host), default);

        Assert.Equal(200, reply.Status);
        Assert.Empty(host.Requested);
    }

    /// <summary>An event that is not about a payment is acknowledged and nothing is read.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_NonPaymentEvent_IsAcknowledgedWithoutARead()
    {
        var harness = Harness();
        await RememberPageAsync(harness);
        var host = new RecordingPaymentHostApi();
        var body = WebhookCalls.PaymentEvent("dispute_received", OrderNumber);

        var reply = await harness.Gateway.HandleAsync(
            WebhookCalls.Call(body, WebhookCalls.Sign(body, WebhookCalls.Secret), host), default);

        Assert.Equal(200, reply.Status);
        Assert.Empty(host.Requested);
    }

    /// <summary>A dispute event names the payment's order, so the host reads it and can see a charge-back.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_SignedDisputeEvent_AsksTheHostToReadThePage()
    {
        var harness = Harness();
        await RememberPageAsync(harness);
        var host = new RecordingPaymentHostApi();
        var body = WebhookCalls.DisputeEvent("dispute_lost", OrderNumber);

        var reply = await harness.Gateway.HandleAsync(
            WebhookCalls.Call(body, WebhookCalls.Sign(body, WebhookCalls.Secret), host), default);

        Assert.Equal(200, reply.Status);
        Assert.Equal(new[] { CheckoutComSamples.PageId }, host.Requested.ToArray());
    }

    /// <summary>A page remembered in the other mode is not read by an event of this mode.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_PageOfTheOtherMode_IsNotRead()
    {
        var harness = Harness();
        await harness.Store.SetAsync(
            CheckoutComPageLinks.StoreKey(CheckoutComMode.Production, OrderNumber), CheckoutComSamples.PageId, default);
        var host = new RecordingPaymentHostApi();
        var body = WebhookCalls.PaymentEvent("payment_approved", OrderNumber);

        var reply = await harness.Gateway.HandleAsync(
            WebhookCalls.Call(body, WebhookCalls.Sign(body, WebhookCalls.Secret), host), default);

        Assert.Equal(200, reply.Status);
        Assert.Empty(host.Requested);
    }

    /// <summary>A signature made with another key is refused with 403 and nothing is read or logged.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_WrongSignature_IsRefusedWith403()
    {
        var harness = Harness();
        await RememberPageAsync(harness);
        var host = new RecordingPaymentHostApi();
        var body = WebhookCalls.PaymentEvent("payment_approved", OrderNumber);

        var reply = await harness.Gateway.HandleAsync(
            WebhookCalls.Call(body, WebhookCalls.Sign(body, "another-key"), host), default);

        Assert.Equal(403, reply.Status);
        Assert.Empty(host.Requested);
        Assert.DoesNotContain(
            harness.Logger.Entries, entry => entry.Message.Contains(WebhookCalls.Secret, StringComparison.Ordinal));
    }

    /// <summary>A delivery with no signature header is refused with 403.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_NoSignature_IsRefusedWith403()
    {
        var harness = Harness();
        await RememberPageAsync(harness);
        var host = new RecordingPaymentHostApi();
        var body = WebhookCalls.PaymentEvent("payment_approved", OrderNumber);

        var reply = await harness.Gateway.HandleAsync(WebhookCalls.Call(body, null, host), default);

        Assert.Equal(403, reply.Status);
        Assert.Empty(host.Requested);
    }

    /// <summary>A body changed after it was signed is refused.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_BodyChangedAfterSigning_IsRefusedWith403()
    {
        var harness = Harness();
        await RememberPageAsync(harness);
        var host = new RecordingPaymentHostApi();
        var body = WebhookCalls.PaymentEvent("payment_approved", OrderNumber);
        var signature = WebhookCalls.Sign(body, WebhookCalls.Secret);

        var reply = await harness.Gateway.HandleAsync(
            WebhookCalls.Call(body.Replace("payment_approved", "payment_declined"), signature, host), default);

        Assert.Equal(403, reply.Status);
        Assert.Empty(host.Requested);
    }

    /// <summary>While no webhook key is saved nothing is accepted, and the answer lets Checkout.com retry.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_NoKeySaved_Answers503()
    {
        var harness = new GatewayHarness();
        await RememberPageAsync(harness);
        var host = new RecordingPaymentHostApi();
        var body = WebhookCalls.PaymentEvent("payment_approved", OrderNumber);

        var reply = await harness.Gateway.HandleAsync(
            WebhookCalls.Call(body, WebhookCalls.Sign(body, string.Empty), host), default);

        Assert.Equal(503, reply.Status);
        Assert.Empty(host.Requested);
    }

    /// <summary>A signed body that is not JSON is refused as a bad request.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_SignedBodyThatIsNotAnEvent_Answers400()
    {
        var harness = Harness();
        var host = new RecordingPaymentHostApi();
        const string body = "not json";

        var reply = await harness.Gateway.HandleAsync(
            WebhookCalls.Call(body, WebhookCalls.Sign(body, WebhookCalls.Secret), host), default);

        Assert.Equal(400, reply.Status);
        Assert.Empty(host.Requested);
    }

    /// <summary>A host that cannot be asked to read an order still gets the delivery accepted.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_HostWithoutPaymentApi_IsAcceptedWithAWarning()
    {
        var harness = Harness();
        await RememberPageAsync(harness);
        var body = WebhookCalls.PaymentEvent("payment_approved", OrderNumber);

        var reply = await harness.Gateway.HandleAsync(
            WebhookCalls.Call(body, WebhookCalls.Sign(body, WebhookCalls.Secret), new PlainHostApi()), default);

        Assert.Equal(200, reply.Status);
        Assert.NotEmpty(harness.Logger.Warnings);
        Assert.Equal("Accepted.", TextOf(reply));
    }
}
