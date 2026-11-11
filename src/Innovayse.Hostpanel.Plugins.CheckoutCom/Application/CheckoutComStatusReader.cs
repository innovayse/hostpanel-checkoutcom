using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Application;

/// <summary>
/// Reads the state of a hosted payments page the host asked about: declined when it expired, pending while no
/// payment was made on it, and otherwise the state of the payment made on it. Every answer is first checked to be
/// for what was asked.
/// </summary>
internal sealed class CheckoutComStatusReader
{
    /// <summary>The client to ask with.</summary>
    private readonly ICheckoutComApi _client;

    /// <summary>Logger for the warnings written when an answer does not check out.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes the reader.</summary>
    /// <param name="client">The client to ask with.</param>
    /// <param name="logger">Logger for the warnings written when an answer does not check out.</param>
    public CheckoutComStatusReader(ICheckoutComApi client, ILogger logger)
    {
        _client = client;
        _logger = logger;
    }

    /// <summary>Maps a page, reading the payment made on it when there is one.</summary>
    /// <param name="page">The page as Checkout.com reports it.</param>
    /// <param name="requestedId">The page id the host asked about.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The mapped status.</returns>
    public async Task<GatewayPaymentStatus> ReadAsync(
        CheckoutComPaymentPage page,
        string requestedId,
        CancellationToken ct)
    {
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
