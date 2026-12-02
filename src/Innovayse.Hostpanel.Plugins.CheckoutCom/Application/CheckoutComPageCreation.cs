using Hostpanel.Sdk.Plugins.Payment;
using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Application;

/// <summary>
/// Creates the hosted payments page of a payment, or hands back the page an earlier try of the same order made. The
/// create call has no idempotency key (Checkout.com documents none for hosted payments), so a retry whose first answer
/// was lost would make a second page; the page id remembered for the order number closes that: the page is read again
/// and reused while it still accepts a payment of the same amount and currency.
/// </summary>
internal sealed class CheckoutComPageCreation
{
    /// <summary>The client to ask with.</summary>
    private readonly ICheckoutComApi _client;

    /// <summary>Remembers the page of each order number.</summary>
    private readonly CheckoutComPageStore _pages;

    /// <summary>The mode the page is created in.</summary>
    private readonly CheckoutComMode _mode;

    /// <summary>Logger for the warnings written when the store cannot take a hint.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes the creation.</summary>
    /// <param name="client">The client to ask with.</param>
    /// <param name="pages">Remembers the page of each order number.</param>
    /// <param name="mode">The mode the page is created in.</param>
    /// <param name="logger">Logger.</param>
    public CheckoutComPageCreation(ICheckoutComApi client, CheckoutComPageStore pages, CheckoutComMode mode, ILogger logger)
    {
        _client = client;
        _pages = pages;
        _mode = mode;
        _logger = logger;
    }

    /// <summary>Creates the page of a payment, or reuses the open page of an earlier try of the same order.</summary>
    /// <param name="instruction">The host's payment instruction.</param>
    /// <param name="currency">The currency of the amount.</param>
    /// <param name="settings">The account settings that go into the request.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The page to send the payer to.</returns>
    /// <exception cref="Domain.Exceptions.CheckoutComApiException">Checkout.com refused a call or could not be reached.</exception>
    public async Task<CheckoutComPaymentPage> CreateOrReuseAsync(
        PaymentInstruction instruction,
        CheckoutComCurrency currency,
        CheckoutComPageSettings settings,
        CancellationToken ct)
    {
        var earlier = await _pages.FindAsync(_mode, instruction.OrderNumber, ct);
        if (earlier is not null)
        {
            // A failure of this read is raised, not worked around: a second page would be made for an order that may
            // already have one, and the host retries the creation.
            var page = await _client.GetPaymentPageAsync(earlier, ct);
            if (page is not null
                && page.CanBeReusedFor(earlier, instruction.OrderNumber, instruction.AmountMinor, currency.Alpha))
            {
                return page;
            }
        }

        var created = await _client.CreatePaymentPageAsync(instruction, currency, settings, ct);
        if (!string.IsNullOrEmpty(created.Id))
        {
            await RememberAsync(instruction.OrderNumber, created.Id, ct);
        }

        return created;
    }

    /// <summary>
    /// Remembers the page. It is a hint and nothing depends on it: when the store is full the payment is still handed
    /// to the payer, a warning is logged, and the host's polling settles it.
    /// </summary>
    /// <param name="orderNumber">The host's order number.</param>
    /// <param name="pageId">The id of the page that was created.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the hint is written or the store refused it.</returns>
    private async Task RememberAsync(string orderNumber, string pageId, CancellationToken ct)
    {
        try
        {
            await _pages.RememberAsync(_mode, orderNumber, pageId, ct);
        }
        catch (PluginStoreQuotaException)
        {
            _logger.LogWarning(
                "The plugin store is full, so the page of a new payment could not be remembered; the payment is "
                + "settled by the host's polling instead of by the webhook");
        }
    }
}
