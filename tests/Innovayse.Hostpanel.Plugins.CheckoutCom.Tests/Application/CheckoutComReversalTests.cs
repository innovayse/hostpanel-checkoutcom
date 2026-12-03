using System.Net;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Tests.Application;

/// <summary>Charge-backs and saved cards on the status read, and the card request of a purchase.</summary>
public sealed class CheckoutComReversalTests
{
    /// <summary>Serves a received page and the payment made on it.</summary>
    /// <param name="harness">The harness.</param>
    /// <param name="payment">The payment answer.</param>
    private static void ServePaidPage(GatewayHarness harness, string payment)
    {
        harness.Handler.Reply(
            HttpMethod.Get, CheckoutComSamples.PagePath(), HttpStatusCode.OK, CheckoutComSamples.Page("Payment Received"));
        harness.Handler.Reply(HttpMethod.Get, CheckoutComSamples.PaymentPath(), HttpStatusCode.OK, payment);
    }

    /// <summary>A paid payment whose dispute was lost is reversed, with no transaction id and no amount.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatus_PaidPaymentWithALostDispute_IsReversed()
    {
        var harness = new GatewayHarness();
        ServePaidPage(harness, CheckoutComSamples.Payment("Captured"));
        harness.Handler.Reply(HttpMethod.Get, CheckoutComSamples.DisputesPath, HttpStatusCode.OK, CheckoutComSamples.Disputes("lost"));

        var status = await harness.Gateway.GetStatusAsync(CheckoutComSamples.PageId, default);

        Assert.Equal(GatewayPaymentState.Reversed, status.State);
        Assert.Null(status.TransactionId);
        Assert.Null(status.AmountMinor);
    }

    /// <summary>A dispute that is open or won leaves the payment paid.</summary>
    /// <param name="disputeStatus">The status of the dispute.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("evidence_required")]
    [InlineData("won")]
    [InlineData("a_status_added_later")]
    public async Task GetStatus_PaidPaymentWithAnOpenOrWonDispute_StaysPaid(string disputeStatus)
    {
        var harness = new GatewayHarness();
        ServePaidPage(harness, CheckoutComSamples.Payment("Captured"));
        harness.Handler.Reply(
            HttpMethod.Get, CheckoutComSamples.DisputesPath, HttpStatusCode.OK, CheckoutComSamples.Disputes(disputeStatus));

        var status = await harness.Gateway.GetStatusAsync(CheckoutComSamples.PageId, default);

        Assert.Equal(GatewayPaymentState.Paid, status.State);
    }

    /// <summary>A key that may not read disputes leaves the payment paid, with a warning.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatus_DisputesRefused_StaysPaidWithAWarning()
    {
        var harness = new GatewayHarness();
        ServePaidPage(harness, CheckoutComSamples.Payment("Captured"));
        harness.Handler.Reply(HttpMethod.Get, CheckoutComSamples.DisputesPath, HttpStatusCode.Forbidden, CheckoutComSamples.Error());

        var status = await harness.Gateway.GetStatusAsync(CheckoutComSamples.PageId, default);

        Assert.Equal(GatewayPaymentState.Paid, status.State);
        Assert.Contains(harness.Logger.Warnings, w => w.Template.Contains("a charge-back is not checked", StringComparison.Ordinal));
    }

    /// <summary>A paid payment made to store the card returns the stored card.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatus_PaidPaymentThatStoredTheCard_ReturnsTheSavedMethod()
    {
        var harness = new GatewayHarness();
        ServePaidPage(harness, CheckoutComSamples.CardPayment("Captured", "INV-1001", saveRequested: true));

        var status = await harness.Gateway.GetStatusAsync(CheckoutComSamples.PageId, default);

        Assert.Equal(GatewayPaymentState.Paid, status.State);
        Assert.Equal(CheckoutComSamples.CardId, status.SavedMethod?.MethodRef);
        Assert.Equal("Visa", status.SavedMethod?.Brand);
        Assert.Equal("4242", status.SavedMethod?.Last4);
    }

    /// <summary>A paid payment that was not made to store the card returns no saved method.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatus_PaidPaymentNotMadeToStoreTheCard_ReturnsNoSavedMethod()
    {
        var harness = new GatewayHarness();
        ServePaidPage(harness, CheckoutComSamples.CardPayment("Captured", "INV-1001"));

        var status = await harness.Gateway.GetStatusAsync(CheckoutComSamples.PageId, default);

        Assert.Null(status.SavedMethod);
    }

    /// <summary>A purchase the payer agreed to store names the customer and asks for the card to be stored.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Create_SavePaymentMethod_NamesTheCustomerAndStoresTheCard()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Post,
            CheckoutComSamples.HostedPaymentsPath,
            HttpStatusCode.Created,
            CheckoutComSamples.PageCreated());
        var instruction = new PaymentInstruction(
            "INV-1001", 1050, "https://panel.example.org/return", "Hosting", "en", true, CheckoutComSamples.CustomerId, CheckoutComSamples.ClientEmail);

        await harness.Gateway.CreatePaymentAsync(instruction, default);

        using var body = JsonDocument.Parse(Assert.Single(harness.Handler.Requests).Body);
        var root = body.RootElement;
        Assert.Equal(CheckoutComSamples.CustomerId, root.GetProperty("customer").GetProperty("id").GetString());
        Assert.False(root.GetProperty("customer").TryGetProperty("email", out _));
        Assert.Equal(
            "enabled",
            root.GetProperty("payment_method_configuration").GetProperty("card").GetProperty("store_payment_details").GetString());
        Assert.True(root.GetProperty("metadata").GetProperty("savePaymentMethod").GetBoolean());
        Assert.True(root.GetProperty("3ds").GetProperty("enabled").GetBoolean());
    }

    /// <summary>A purchase that is not stored sends no card configuration and keeps the e-mail address.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Create_WithoutSavePaymentMethod_SendsNoCardConfiguration()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Post,
            CheckoutComSamples.HostedPaymentsPath,
            HttpStatusCode.Created,
            CheckoutComSamples.PageCreated());
        var instruction = new PaymentInstruction(
            "INV-1001", 1050, "https://panel.example.org/return", "Hosting", "en", false, null, CheckoutComSamples.ClientEmail);

        await harness.Gateway.CreatePaymentAsync(instruction, default);

        using var body = JsonDocument.Parse(Assert.Single(harness.Handler.Requests).Body);
        var root = body.RootElement;
        Assert.False(root.TryGetProperty("payment_method_configuration", out _));
        Assert.False(root.GetProperty("metadata").TryGetProperty("savePaymentMethod", out _));
        Assert.Equal(CheckoutComSamples.ClientEmail, root.GetProperty("customer").GetProperty("email").GetString());
    }
}
