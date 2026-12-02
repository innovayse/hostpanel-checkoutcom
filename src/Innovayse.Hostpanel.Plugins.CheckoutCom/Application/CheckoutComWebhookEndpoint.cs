using System.Text;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Host;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Application;

/// <summary>
/// Answers the webhook Checkout.com calls when a payment changes. A delivery is a hint, never proof: the endpoint
/// marks nothing paid, it only asks the host to read the order from Checkout.com now (the host then calls the status
/// read of the plugin), so a payer who finished is seen at once instead of at the next scheduled read. A delivery is
/// accepted only when its signature matches the key of the webhook action; every other delivery is refused before its
/// body is read. The event names the order number, and the page id the host knows the order by is read back from the
/// store, so an order this plugin never made a page for, or made one for too long ago, is acknowledged without a read.
/// </summary>
internal sealed class CheckoutComWebhookEndpoint
{
    /// <summary>The media type of the plain sentence an answer carries.</summary>
    private const string TextContentType = "text/plain; charset=utf-8";

    /// <summary>
    /// The status of a delivery whose signature does not match or is missing. The SDK refuses 401 for a raw reply and
    /// asks for 403 to refuse a caller.
    /// </summary>
    private const int ForbiddenStatus = 403;

    /// <summary>The status answered when the delivery cannot be accepted yet and Checkout.com should retry.</summary>
    private const int UnavailableStatus = 503;

    /// <summary>The status of a delivery whose body is not an event.</summary>
    private const int BadRequestStatus = 400;

    /// <summary>The status of an accepted delivery.</summary>
    private const int AcceptedStatus = 200;

    /// <summary>Reads the body of a delivery.</summary>
    private readonly ICheckoutComWebhookReader _reader;

    /// <summary>Remembers the page of each order number.</summary>
    private readonly CheckoutComPageStore _pages;

    /// <summary>The mode of the plugin, which the pages are looked up under.</summary>
    private readonly CheckoutComMode _mode;

    /// <summary>The key of the webhook action of the mode, or <see langword="null"/> when none is set.</summary>
    private readonly string? _secret;

    /// <summary>Structured logger.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes the endpoint.</summary>
    /// <param name="reader">Reads the body of a delivery.</param>
    /// <param name="pages">Remembers the page of each order number.</param>
    /// <param name="mode">The mode of the plugin.</param>
    /// <param name="secret">The key of the webhook action of the mode, or <see langword="null"/> when none is set.</param>
    /// <param name="logger">Structured logger.</param>
    public CheckoutComWebhookEndpoint(
        ICheckoutComWebhookReader reader,
        CheckoutComPageStore pages,
        CheckoutComMode mode,
        string? secret,
        ILogger logger)
    {
        _reader = reader;
        _pages = pages;
        _mode = mode;
        _secret = secret;
        _logger = logger;
    }

    /// <summary>Answers one delivery.</summary>
    /// <param name="call">The callback the host forwarded.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// 200 for an accepted delivery, whether or not it asked for a read, 400 for a body that is not an event, 403 for a
    /// signature that does not match or is missing, and 503 while no webhook key is saved.
    /// </returns>
    public async Task<PluginReply> HandleAsync(PluginCall call, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(_secret))
        {
            // Nothing can be verified, so nothing is accepted; 503 makes Checkout.com deliver again once the key is saved.
            _logger.LogWarning("A Checkout.com webhook arrived but no webhook key is set for the configured mode");
            return Answer(UnavailableStatus, "The webhook key is not set.");
        }

        if (!CheckoutComWebhookSignature.Matches(call.Body.Span, SignatureOf(call), _secret))
        {
            _logger.LogWarning("A Checkout.com webhook arrived with a signature that does not match, so it was refused");
            return Answer(ForbiddenStatus, "The signature does not match.");
        }

        var received = _reader.Read(call.Body.Span);
        if (received is null)
        {
            return Answer(BadRequestStatus, "The body is not a webhook event.");
        }

        if (received.OrderNumberToRead is { } orderNumber
            && await _pages.FindAsync(_mode, orderNumber, ct) is { } pageId)
        {
            await RequestReadAsync(call.Host, pageId, ct);
        }

        return Answer(AcceptedStatus, "Accepted.");
    }

    /// <summary>Asks the host to read the order, when the host can.</summary>
    /// <param name="host">The host API of the call.</param>
    /// <param name="pageId">The gateway order id to read.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the host has taken the request.</returns>
    private async Task RequestReadAsync(IPluginHostApi host, string pageId, CancellationToken ct)
    {
        if (host is not IPluginHostPaymentApi paymentHost)
        {
            // A host without the capability still reads pending orders on its own schedule, so the delivery is accepted.
            _logger.LogWarning("The host cannot be asked to read an order, so the order read was skipped");
            return;
        }

        await paymentHost.RequestOrderReadAsync(pageId, ct);
    }

    /// <summary>Finds the signature header of a delivery, whatever the case of its name.</summary>
    /// <param name="call">The callback.</param>
    /// <returns>The first value of the header, or <see langword="null"/> when there is none.</returns>
    private static string? SignatureOf(PluginCall call)
    {
        return call.Headers
            .FirstOrDefault(h => string.Equals(h.Key, CheckoutComWebhookSignature.HeaderName, StringComparison.OrdinalIgnoreCase))
            .Value?.FirstOrDefault();
    }

    /// <summary>Builds the plain text answer Checkout.com reads the status of.</summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="sentence">A short sentence for whoever reads the delivery log.</param>
    /// <returns>The reply.</returns>
    private static PluginReply Answer(int status, string sentence)
    {
        return PluginReply.Raw(status, Encoding.UTF8.GetBytes(sentence), TextContentType);
    }
}
