using System.Net;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Tests.Application;

/// <summary>
/// A retried payment creation: Checkout.com documents no idempotency key for hosted payments, so the plugin remembers
/// the page of each order number and reuses it while it still accepts the same payment.
/// </summary>
public sealed class CheckoutComRetriedCreationTests
{
    /// <summary>The address the payer returns to.</summary>
    private const string ReturnUrl = "https://panel.example.org/invoices/1001/return";

    /// <summary>Builds the instruction of an invoice.</summary>
    /// <param name="amountMinor">The amount in minor units.</param>
    /// <returns>The instruction.</returns>
    private static PaymentInstruction Instruction(long amountMinor = 1050)
    {
        return new PaymentInstruction("INV-1001", amountMinor, ReturnUrl, "Hosting, one month", "en");
    }

    /// <summary>Serves the answers of a page create, then of a page read.</summary>
    /// <param name="harness">The harness.</param>
    /// <param name="pageRead">The answer of the page read of the retry.</param>
    private static void Serve(GatewayHarness harness, string pageRead)
    {
        harness.Handler.Reply(
            HttpMethod.Post, CheckoutComSamples.HostedPaymentsPath, HttpStatusCode.Created, CheckoutComSamples.PageCreated());
        harness.Handler.Reply(HttpMethod.Get, CheckoutComSamples.PagePath(), HttpStatusCode.OK, pageRead);
    }

    /// <summary>Counts the page creations the fake received.</summary>
    /// <param name="harness">The harness.</param>
    /// <returns>The count.</returns>
    private static int Creations(GatewayHarness harness)
    {
        return harness.Handler.Requests.Count(r => r.Method == HttpMethod.Post);
    }

    /// <summary>The first creation remembers the page under the order number.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Create_RemembersThePageOfTheOrder()
    {
        var harness = new GatewayHarness();
        Serve(harness, CheckoutComSamples.FullPage("Payment Pending"));

        await harness.Gateway.CreatePaymentAsync(Instruction(), default);

        var key = CheckoutComPageLinks.StoreKey(CheckoutComMode.Sandbox, "INV-1001");
        Assert.Equal(CheckoutComSamples.PageId, await harness.Store.GetAsync(key, default));
    }

    /// <summary>A retry for the same order gets the still open page and no second page is created.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Retry_ForTheSameOrder_ReusesTheOpenPage()
    {
        var harness = new GatewayHarness();
        Serve(harness, CheckoutComSamples.FullPage("Payment Pending"));

        var first = await harness.Gateway.CreatePaymentAsync(Instruction(), default);
        var retry = await harness.Gateway.CreatePaymentAsync(Instruction(), default);

        Assert.Equal(first, retry);
        Assert.Equal(1, Creations(harness));
    }

    /// <summary>A retry whose earlier page has lapsed creates a new page.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Retry_AfterThePageExpired_CreatesANewPage()
    {
        var harness = new GatewayHarness();
        Serve(harness, CheckoutComSamples.FullPage("Expired"));

        await harness.Gateway.CreatePaymentAsync(Instruction(), default);
        await harness.Gateway.CreatePaymentAsync(Instruction(), default);

        Assert.Equal(2, Creations(harness));
    }

    /// <summary>A retry whose earlier page was already paid creates a new page rather than hand out a paid one.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Retry_AfterThePageWasPaid_CreatesANewPage()
    {
        var harness = new GatewayHarness();
        Serve(harness, CheckoutComSamples.FullPage("Payment Received"));

        await harness.Gateway.CreatePaymentAsync(Instruction(), default);
        await harness.Gateway.CreatePaymentAsync(Instruction(), default);

        Assert.Equal(2, Creations(harness));
    }

    /// <summary>A retry whose invoice amount changed never reuses the page of the old amount.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Retry_WithAnotherAmount_CreatesANewPage()
    {
        var harness = new GatewayHarness();
        Serve(harness, CheckoutComSamples.FullPage("Payment Pending"));

        await harness.Gateway.CreatePaymentAsync(Instruction(), default);
        await harness.Gateway.CreatePaymentAsync(Instruction(2000), default);

        Assert.Equal(2, Creations(harness));
    }

    /// <summary>A retry whose earlier page reads back for another currency creates a new page.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Retry_WithAnotherCurrency_CreatesANewPage()
    {
        var harness = new GatewayHarness();
        Serve(harness, CheckoutComSamples.FullPage("Payment Pending", currency: "GBP"));

        await harness.Gateway.CreatePaymentAsync(Instruction(), default);
        await harness.Gateway.CreatePaymentAsync(Instruction(), default);

        Assert.Equal(2, Creations(harness));
    }

    /// <summary>A retry whose earlier page Checkout.com no longer knows creates a new page.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Retry_WhenThePageIsUnknown_CreatesANewPage()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Post, CheckoutComSamples.HostedPaymentsPath, HttpStatusCode.Created, CheckoutComSamples.PageCreated());
        harness.Handler.Reply(HttpMethod.Get, CheckoutComSamples.PagePath(), HttpStatusCode.NotFound, "{}");

        await harness.Gateway.CreatePaymentAsync(Instruction(), default);
        await harness.Gateway.CreatePaymentAsync(Instruction(), default);

        Assert.Equal(2, Creations(harness));
    }

    /// <summary>A page read that fails is raised, so no second page is made for an order that may have one.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Retry_WhenThePageCannotBeRead_RaisesAndCreatesNoSecondPage()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Post, CheckoutComSamples.HostedPaymentsPath, HttpStatusCode.Created, CheckoutComSamples.PageCreated());
        harness.Handler.Reply(HttpMethod.Get, CheckoutComSamples.PagePath(), HttpStatusCode.InternalServerError, "{}");

        await harness.Gateway.CreatePaymentAsync(Instruction(), default);
        await Assert.ThrowsAnyAsync<Exception>(() => harness.Gateway.CreatePaymentAsync(Instruction(), default));

        Assert.Equal(1, Creations(harness));
    }
}
