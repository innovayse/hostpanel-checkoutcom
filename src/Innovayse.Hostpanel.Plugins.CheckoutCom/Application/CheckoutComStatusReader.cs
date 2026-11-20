using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain.Exceptions;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Application;

/// <summary>
/// Reads the state of a hosted payments page the host asked about: declined when Checkout.com does not know the page or
/// it expired, pending while no payment was made on it, and otherwise the state of the payment made on it. Every answer
/// is first checked to be for what was asked.
/// </summary>
internal sealed class CheckoutComStatusReader
{
    /// <summary>The raw status handed to the host for a page Checkout.com does not know.</summary>
    private const string UnknownPageText = "NotFound";

    /// <summary>The client to ask with.</summary>
    private readonly ICheckoutComApi _client;

    /// <summary>Tells a page that never existed from one made in the other environment.</summary>
    private readonly CheckoutComModeCheck _modeCheck;

    /// <summary>Logger for the warnings written when an answer does not check out.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes the reader.</summary>
    /// <param name="client">The client to ask with.</param>
    /// <param name="modeCheck">Tells a page that never existed from one made in the other environment.</param>
    /// <param name="logger">Logger for the warnings written when an answer does not check out.</param>
    public CheckoutComStatusReader(ICheckoutComApi client, CheckoutComModeCheck modeCheck, ILogger logger)
    {
        _client = client;
        _modeCheck = modeCheck;
        _logger = logger;
    }

    /// <summary>Reads a page, and the payment made on it when there is one.</summary>
    /// <param name="requestedId">The page id the host asked about.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The mapped status.</returns>
    /// <exception cref="CheckoutComRefusalException">The page is unknown here but exists in the other mode.</exception>
    public async Task<GatewayPaymentStatus> ReadAsync(string requestedId, CancellationToken ct)
    {
        var page = await _client.GetPaymentPageAsync(requestedId, ct);
        if (page is null)
        {
            await _modeCheck.ThrowWhenPageIsInOtherModeAsync(requestedId, ct);

            // Declined like a page that never completed: Checkout.com has no such page to wait for.
            return new GatewayPaymentStatus(GatewayPaymentState.Declined, null, UnknownPageText);
        }

        var raw = CheckoutComStatusWords.ForHost(page.Status);
        if (!page.IsFor(requestedId))
        {
            _logger.LogWarning(
                "Checkout.com payment page {PageId} was asked for but the answer is for another page, " +
                "so it is reported as pending",
                requestedId);
            return new GatewayPaymentStatus(GatewayPaymentState.Pending, null, raw);
        }

        var status = CheckoutComStatusWords.Parse(page.Status, CheckoutComPageStatus.Unknown);
        if (status == CheckoutComPageStatus.Expired)
        {
            return new GatewayPaymentStatus(GatewayPaymentState.Declined, null, raw);
        }

        if (status != CheckoutComPageStatus.PaymentReceived)
        {
            return new GatewayPaymentStatus(GatewayPaymentState.Pending, null, raw);
        }

        if (string.IsNullOrEmpty(page.PaymentId))
        {
            _logger.LogWarning(
                "Checkout.com payment page {PageId} reads {Status} but names no payment, so it is reported as pending",
                requestedId,
                status);
            return new GatewayPaymentStatus(GatewayPaymentState.Pending, null, raw);
        }

        var payment = await _client.GetPaymentAsync(page.PaymentId, ct);
        return CheckoutComPaymentStatusMapper.Map(payment, page.PaymentId, _logger);
    }
}
