using Hostpanel.Sdk.Base;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Exceptions.Enums;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Application;

/// <summary>
/// Checkout.com payment gateway plugin. A payment is a hosted payments page the payer completes on Checkout.com's own
/// page; the plugin reads its state when the host asks for the status and refunds the payment on request. It has no
/// webhook: the SDK gives a callback no way to settle a payment, so settlement is the host's polling of
/// <see cref="GetStatusAsync"/>, which always reads Checkout.com's own state. It does not implement
/// <see cref="IPaymentCancelPlugin"/>: a hosted payments page that nobody pays lapses on Checkout.com's side without
/// a call. Configured from the admin Integrations page through the <c>integration:checkoutcom:*</c> settings.
/// </summary>
public sealed class CheckoutComPaymentGateway : PaymentGatewayBase, IPaymentPlugin
{
    /// <summary>The plugin id as declared in plugin.json.</summary>
    public const string PluginId = "checkoutcom";

    /// <summary>
    /// What <see cref="CurrencyCode"/> answers while the currency setting names a currency the plugin does not charge
    /// in. It matches no currency of an invoice, so the host does not offer the gateway, and a payment is refused
    /// with a message that names the setting.
    /// </summary>
    private const string NoCurrency = "";

    /// <summary>Structured logger, also passed through to the API client.</summary>
    private readonly ILogger<CheckoutComPaymentGateway> _logger;

    /// <summary>HTTP client used for every call to Checkout.com.</summary>
    private readonly HttpClient _http;

    /// <summary>The clock the timeout of every call runs on.</summary>
    private readonly TimeProvider _time;

    /// <summary>Reads and checks the saved settings.</summary>
    private readonly CheckoutComSettings _settings;

    /// <summary>Initializes the gateway; called by the plugin activator through its public constructor.</summary>
    /// <param name="configuration">Composed configuration carrying the integration settings.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="httpClientFactory">Factory for the outbound HTTP client.</param>
    public CheckoutComPaymentGateway(
        IConfiguration configuration,
        ILogger<CheckoutComPaymentGateway> logger,
        IHttpClientFactory httpClientFactory)
        : this(configuration, logger, httpClientFactory.CreateClient(PluginId), TimeProvider.System)
    {
    }

    /// <summary>
    /// Test seam: initializes the gateway with an explicit HTTP client and clock. Internal on purpose, so the activator
    /// only ever sees the factory constructor (a bare <see cref="HttpClient"/> is not registered for injection).
    /// </summary>
    /// <param name="configuration">Composed configuration carrying the integration settings.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="httpClient">HTTP client used for Checkout.com calls.</param>
    /// <param name="time">The clock the timeout of every call runs on.</param>
    internal CheckoutComPaymentGateway(
        IConfiguration configuration,
        ILogger<CheckoutComPaymentGateway> logger,
        HttpClient httpClient,
        TimeProvider time)
        : base(PluginId, configuration, logger)
    {
        _logger = logger;
        _http = httpClient;
        _time = time;
        _settings = new CheckoutComSettings(GetConfig);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Never throws, so the host can list gateways whatever is saved: a currency setting the plugin cannot charge in
    /// answers an empty code that matches no invoice, and <see cref="CreatePaymentAsync"/> refuses it.
    /// </remarks>
    public string CurrencyCode => CheckoutComCurrencies.FromAlpha(_settings.CurrencyAlpha())?.Numeric ?? NoCurrency;

    /// <inheritdoc/>
    /// <exception cref="ArgumentOutOfRangeException">The amount is not above zero.</exception>
    /// <exception cref="ArgumentException">The return URL is not an absolute https address.</exception>
    /// <exception cref="InvalidOperationException">A setting is missing or wrong.</exception>
    /// <exception cref="CheckoutComApiException">Checkout.com refused the call or could not be reached.</exception>
    /// <exception cref="CheckoutComRefusalException">Checkout.com named no page of its own.</exception>
    public async Task<PaymentSession> CreatePaymentAsync(PaymentInstruction instruction, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        if (instruction.AmountMinor <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(instruction),
                instruction.AmountMinor,
                "A payment amount must be positive.");
        }

        // https only: the payer is sent back to this address, so it must not travel in clear.
        if (!Uri.TryCreate(instruction.ReturnUrl, UriKind.Absolute, out var returnUri)
            || returnUri.Scheme != Uri.UriSchemeHttps)
        {
            throw new ArgumentException("The return URL must be an absolute https address.", nameof(instruction));
        }

        var currency = _settings.Currency();
        var settings = _settings.PageSettings();
        var page = await CreateClient().CreatePaymentPageAsync(instruction, currency, settings, ct);

        // The payer is sent to whatever address Checkout.com names; only a Checkout.com address may reach the host.
        if (string.IsNullOrEmpty(page.Id)
            || page.RedirectUrl is not { } redirectUrl
            || !CheckoutComHosts.IsCheckoutHttpsUrl(redirectUrl))
        {
            throw new CheckoutComRefusalException(
                CheckoutComRefusalKind.ForeignRedirect,
                "Checkout.com: the answer names no payment page of Checkout.com's own.");
        }

        return new PaymentSession(page.Id, redirectUrl);
    }

    /// <inheritdoc/>
    /// <exception cref="InvalidOperationException">A setting is missing or wrong.</exception>
    /// <exception cref="CheckoutComRefusalException">
    /// The page is unknown under the key of the mode but known under the other mode's key.
    /// </exception>
    /// <exception cref="CheckoutComApiException">
    /// Checkout.com refused the call, or the look under the other mode's key, for a reason other than a missing page,
    /// or could not be reached.
    /// </exception>
    public async Task<GatewayPaymentStatus> GetStatusAsync(string gatewayOrderId, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gatewayOrderId);
        var client = CreateClient();

        CheckoutComPaymentPage page;
        try
        {
            page = await client.GetPaymentPageAsync(gatewayOrderId, ct);
        }
        catch (CheckoutComApiException ex) when (ex.Kind == CheckoutComFailureKind.NotFound)
        {
            await ThrowWhenInTheOtherModeAsync(gatewayOrderId, ct);

            // The page is unknown to Checkout.com: treated as declined, like a page that never completed.
            var raw = nameof(CheckoutComFailureKind.NotFound);
            return new GatewayPaymentStatus(GatewayPaymentState.Declined, null, raw);
        }

        return await new CheckoutComStatusReader(client, _logger).ReadAsync(page, gatewayOrderId, ct);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Refused: a refund without a host refund id cannot be repeated safely. The host calls
    /// <see cref="RefundAsync(RefundInstruction, CancellationToken)"/>. The returned task is faulted with a
    /// <see cref="NotSupportedException"/>.
    /// </remarks>
    public Task<string> RefundAsync(string gatewayOrderId, long amountMinor, CancellationToken ct)
    {
        return Task.FromException<string>(new NotSupportedException(
            "A Checkout.com refund needs the host's refund id, so a retry cannot refund twice."));
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The host's <see cref="RefundInstruction.RefundId"/> becomes the <c>Cko-Idempotency-Key</c> and the reference of
    /// the refund. A retry first looks the reference up among the actions of the payment and answers the id of the
    /// refund found, so it never refunds twice even after Checkout.com has forgotten the key. When the total refunded
    /// already covers this refund and no action carries the reference, the retry cannot be told from a new refund and
    /// nothing is sent.
    /// </remarks>
    /// <exception cref="CheckoutComRefusalException">
    /// The refund is refused, see <see cref="CheckoutComRefunds"/>.
    /// </exception>
    public async Task<string> RefundAsync(RefundInstruction instruction, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentException.ThrowIfNullOrWhiteSpace(instruction.GatewayOrderId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(instruction.AmountMinor);
        ArgumentOutOfRangeException.ThrowIfNegative(instruction.AlreadyRefundedMinor);

        // A blank id would protect nothing, so it is refused before any call.
        var requestId = CheckoutComRequestIds.ForRefund(instruction.RefundId);
        return await new CheckoutComRefunds(CreateClient(), _logger).RefundAsync(
            instruction.GatewayOrderId,
            instruction.AmountMinor,
            requestId,
            instruction.AlreadyRefundedMinor,
            ct);
    }

    /// <summary>
    /// Called when Checkout.com does not know a page under the key of the current mode. If the key of the other mode
    /// is saved and Checkout.com knows the page under it, the page was made in the other mode, which is a setup mistake
    /// the administrator must see, not a payment that never completed. Only a missing page under the other key counts
    /// as "not there"; any other answer (a refused key, a rate limit, an outage, a timeout) is raised, since the
    /// question was not answered.
    /// </summary>
    /// <param name="pageId">The payment page id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the check is done.</returns>
    /// <exception cref="CheckoutComRefusalException">The page exists under the other mode's key.</exception>
    /// <exception cref="CheckoutComApiException">
    /// Checkout.com refused the look under the other key for a reason other than a missing page, or could
    /// not be reached.
    /// </exception>
    private async Task ThrowWhenInTheOtherModeAsync(string pageId, CancellationToken ct)
    {
        var mode = _settings.Mode();
        var other = mode == CheckoutComMode.Sandbox ? CheckoutComMode.Production : CheckoutComMode.Sandbox;
        if (!_settings.HasUsableSecretKey(other))
        {
            return;
        }

        try
        {
            await CreateClient(other).GetPaymentPageAsync(pageId, ct);
        }
        catch (CheckoutComApiException ex) when (ex.Kind == CheckoutComFailureKind.NotFound)
        {
            return;
        }

        throw new CheckoutComRefusalException(
            CheckoutComRefusalKind.ModeMismatch,
            $"Checkout.com: the payment page exists in {CheckoutComSettings.ModeName(other)} mode, but the plugin is " +
            $"set to {CheckoutComSettings.ModeName(mode)} mode. Set the 'mode' setting to match the payment.");
    }

    /// <summary>Gets the low-level client for the plugin's current mode.</summary>
    /// <returns>A configured <see cref="ICheckoutComApi"/>.</returns>
    /// <exception cref="InvalidOperationException">A setting is missing or wrong.</exception>
    private ICheckoutComApi CreateClient()
    {
        return CreateClient(_settings.Mode());
    }

    /// <summary>
    /// Gets the low-level client for the key of one mode. It holds no state beyond the key and the host, so it is
    /// built per call and a changed setting takes effect at once. This is the only place a client is built, and a key
    /// of the wrong mode is refused here, before any call.
    /// </summary>
    /// <param name="mode">The mode whose key authorises the calls.</param>
    /// <returns>A configured <see cref="ICheckoutComApi"/>.</returns>
    /// <exception cref="InvalidOperationException">
    /// The key of the mode is missing or does not belong to the mode, or the account prefix is not valid.
    /// </exception>
    private ICheckoutComApi CreateClient(CheckoutComMode mode)
    {
        var secretKey = _settings.SecretKey(mode);
        return new CheckoutComApiClient(_http, _settings.BaseAddress(mode), secretKey, _logger, _time);
    }
}
