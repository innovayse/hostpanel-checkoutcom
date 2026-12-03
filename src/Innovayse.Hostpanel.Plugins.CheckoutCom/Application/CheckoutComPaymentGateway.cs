using System.Net;
using Hostpanel.Sdk.Base;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Lifecycle;
using Hostpanel.Sdk.Plugins.Payment;
using Hostpanel.Sdk.Plugins.Store;
using Hostpanel.Sdk.Plugins.StoredCredentials;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Application;

/// <summary>
/// Checkout.com payment gateway plugin. A payment is a hosted payments page the payer completes on Checkout.com's own
/// page; the plugin reads its state when the host asks for the status and refunds the payment on request, or voids it
/// when it was authorized and never captured. The check behind the Test Connection button reads a page that cannot
/// exist, which tells a key Checkout.com refuses from one it accepts. Settlement is the host's polling of
/// <see cref="GetStatusAsync(string, CancellationToken)"/>, which always reads Checkout.com's own state; the one
/// callback route is a webhook that only asks the host to read an order sooner, see
/// <see cref="CheckoutComWebhookEndpoint"/>. A retried creation reuses the page still open for the order, see
/// <see cref="CheckoutComPageCreation"/>. It does not implement
/// <see cref="IPaymentCancelPlugin"/>: a hosted payments page that nobody pays lapses on Checkout.com's side without a
/// call. It keeps cards for renewals: a client's card is stored by a hosted page that takes no money (or by the page of
/// a purchase the payer agreed to store), and a later renewal is a merchant initiated payment with the stored card, see
/// <see cref="CheckoutComStoredCredentials"/>. A dispute lost on a paid payment is reported as reversed. Configured from the admin Integrations page through the <c>integration:checkoutcom:*</c> settings.
/// </summary>
public sealed class CheckoutComPaymentGateway : PaymentGatewayBase, IStoredCredentialPlugin, IPluginStatus, IPluginEndpoints
{
    /// <summary>The plugin id as declared in plugin.json.</summary>
    public const string PluginId = "checkoutcom";

    /// <summary>
    /// What <see cref="CurrencyCode"/> answers while the currency setting names a currency the plugin does not charge
    /// in. The property cannot answer nothing, so this is a placeholder only: <see cref="AcceptsCurrency"/> answers
    /// false for every currency in that state, whatever the placeholder is.
    /// </summary>
    private const string NoCurrency = "";

    /// <summary>
    /// The id of a page that cannot exist, which the connection check asks for: a key Checkout.com accepts is answered
    /// with a 404 for it, and a key it refuses with a 401.
    /// </summary>
    private const string ProbePageId = "hpp_connection_check";

    /// <summary>Structured logger, also passed through to the API client.</summary>
    private readonly ILogger<CheckoutComPaymentGateway> _logger;

    /// <summary>HTTP client used for every call to Checkout.com.</summary>
    private readonly HttpClient _http;

    /// <summary>The clock the timeout of every call runs on.</summary>
    private readonly TimeProvider _time;

    /// <summary>Reads and checks the saved settings.</summary>
    private readonly CheckoutComSettings _settings;

    /// <summary>Remembers the page created for each order number, in the plugin's own store.</summary>
    private readonly CheckoutComPageStore _pages;

    /// <summary>Initializes the gateway; called by the plugin activator through its public constructor.</summary>
    /// <param name="configuration">Composed configuration carrying the integration settings.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="httpClientFactory">Factory for the outbound HTTP client.</param>
    /// <param name="store">The plugin's own store, which the host provides to a plugin that asks for it.</param>
    public CheckoutComPaymentGateway(
        IConfiguration configuration,
        ILogger<CheckoutComPaymentGateway> logger,
        IHttpClientFactory httpClientFactory,
        IPluginStore store)
        : this(configuration, logger, httpClientFactory.CreateClient(PluginId), store, TimeProvider.System)
    {
    }

    /// <summary>
    /// Test seam: initializes the gateway with an explicit HTTP client and clock. Internal on purpose, so the activator
    /// only ever sees the factory constructor (a bare <see cref="HttpClient"/> is not registered for injection).
    /// </summary>
    /// <param name="configuration">Composed configuration carrying the integration settings.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="httpClient">HTTP client used for Checkout.com calls.</param>
    /// <param name="store">The plugin's own store.</param>
    /// <param name="time">The clock the timeout of every call runs on.</param>
    internal CheckoutComPaymentGateway(
        IConfiguration configuration,
        ILogger<CheckoutComPaymentGateway> logger,
        HttpClient httpClient,
        IPluginStore store,
        TimeProvider time)
        : base(PluginId, configuration, logger)
    {
        _logger = logger;
        _http = httpClient;
        _time = time;
        _settings = new CheckoutComSettings(GetConfig);
        _pages = new CheckoutComPageStore(store);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Never throws, so the host can list gateways whatever is saved: a currency setting the plugin cannot charge in
    /// answers a placeholder, <see cref="AcceptsCurrency"/> refuses every currency, and
    /// <see cref="CreatePaymentAsync"/> refuses the payment with a message that names the setting.
    /// </remarks>
    public string CurrencyCode => ConfiguredCurrency()?.Numeric ?? NoCurrency;

    /// <inheritdoc/>
    /// <remarks>
    /// Only the one currency the setting names is accepted. While the setting names a currency the plugin does not
    /// charge in, no currency is accepted, so the host does not offer the gateway for any invoice. Never throws.
    /// </remarks>
    public bool AcceptsCurrency(string currencyNumeric)
    {
        return ConfiguredCurrency() is { } currency && currency.Numeric == currencyNumeric;
    }

    /// <inheritdoc/>
    /// <exception cref="ArgumentOutOfRangeException">The amount is not above zero.</exception>
    /// <exception cref="ArgumentException">The return URL is not an absolute https address.</exception>
    /// <exception cref="InvalidOperationException">A setting is missing or wrong.</exception>
    /// <remarks>
    /// A retry for an order number whose page still accepts a payment of the same amount and currency gets that page
    /// back instead of a second one.
    /// </remarks>
    /// <exception cref="CheckoutComApiException">Checkout.com refused the call or could not be reached.</exception>
    /// <exception cref="CheckoutComRefusalException">
    /// Checkout.com named no page, or a redirect address that is not its own.
    /// </exception>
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
        var mode = _settings.Mode();
        var creation = new CheckoutComPageCreation(CreateClient(mode), _pages, mode, _logger);
        var page = await creation.CreateOrReuseAsync(instruction, currency, settings, ct);

        if (string.IsNullOrEmpty(page.Id) || string.IsNullOrEmpty(page.RedirectUrl))
        {
            throw new CheckoutComRefusalException(
                CheckoutComRefusalKind.MissingPage,
                "Checkout.com: the answer names no payment page or no address to send the payer to.");
        }

        // The payer is sent to whatever address Checkout.com names; only a Checkout.com address may reach the host.
        if (!CheckoutComHosts.IsCheckoutHttpsUrl(page.RedirectUrl))
        {
            throw new CheckoutComRefusalException(
                CheckoutComRefusalKind.ForeignRedirect,
                "Checkout.com: the answer names an address to send the payer to that is not Checkout.com's own.");
        }

        return new PaymentSession(page.Id, page.RedirectUrl);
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
        var mode = _settings.Mode();
        var reader = new CheckoutComStatusReader(CreateClient(mode), ModeCheckFor(mode), _logger);
        return await reader.ReadAsync(gatewayOrderId, ct);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The check behind the Test Connection button. A setting that is missing or wrong, or a key Checkout.com refuses
    /// (401 or 403), is unavailable; the detail names the setting or the environment and never a key or a vendor body.
    /// A page that does not exist is the answer of a key that works, so it is healthy.
    /// </remarks>
    public async Task<PluginStatusReport> GetStatusAsync(CancellationToken ct)
    {
        CheckoutComMode mode;
        ICheckoutComApi client;
        try
        {
            // Everything a payment needs is read here, so the button also catches a setting that would stop one.
            mode = _settings.Mode();
            _ = _settings.Currency();
            _ = _settings.PageSettings();
            client = CreateClient(mode);
        }
        catch (InvalidOperationException ex)
        {
            return new PluginStatusReport(PluginHealth.Unavailable, ex.Message);
        }

        try
        {
            await client.GetPaymentPageAsync(ProbePageId, ct);
        }
        catch (CheckoutComApiException ex) when (ex.Status is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            return new PluginStatusReport(
                PluginHealth.Unavailable, $"Checkout.com rejected the secret key for the {mode} environment.");
        }
        catch (CheckoutComApiException ex)
        {
            return new PluginStatusReport(PluginHealth.Unavailable, $"Checkout.com could not be asked: {ex.Message}");
        }

        return new PluginStatusReport(
            PluginHealth.Healthy, $"Checkout.com accepted the secret key for the {mode} environment.");
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The host's <see cref="RefundInstruction.RefundId"/> becomes the <c>Cko-Idempotency-Key</c> and the reference of
    /// the refund. A retry first looks the reference up among the actions of the payment and answers the id of the
    /// refund found, so it never refunds twice even after Checkout.com has forgotten the key. When the total refunded
    /// already covers this refund and no action carries the reference, the retry cannot be told from a new refund and
    /// nothing is sent to Checkout.com. A payment that was authorized and never captured has no money to send back, so
    /// a refund of all of it voids it under the same id, and a retry finds that void; a part of it is refused.
    /// </remarks>
    /// <exception cref="InvalidOperationException">A setting is missing or wrong.</exception>
    /// <exception cref="CheckoutComRefusalException">
    /// The refund is refused, see <see cref="CheckoutComRefunds"/>.
    /// </exception>
    /// <exception cref="CheckoutComApiException">Checkout.com refused a call or could not be reached.</exception>
    public async Task<string> RefundAsync(RefundInstruction instruction, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentException.ThrowIfNullOrWhiteSpace(instruction.GatewayOrderId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(instruction.AmountMinor);
        ArgumentOutOfRangeException.ThrowIfNegative(instruction.AlreadyRefundedMinor);

        // A blank id would protect nothing, so it is refused before any call.
        var requestId = CheckoutComRequestIds.ForRefund(instruction.RefundId);
        var mode = _settings.Mode();
        var refunds = new CheckoutComRefunds(CreateClient(mode), ModeCheckFor(mode), _logger);
        return await refunds.RefundAsync(
            instruction.GatewayOrderId,
            instruction.AmountMinor,
            requestId,
            instruction.AlreadyRefundedMinor,
            ct);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The one callback route is the webhook of Checkout.com. The delivery is verified against the key of the webhook
    /// action of the configured mode and only asks the host to read the page of the order its event names, see
    /// <see cref="CheckoutComWebhookEndpoint"/>.
    /// </remarks>
    /// <exception cref="InvalidOperationException">The <c>mode</c> setting is not understood.</exception>
    public async Task<PluginReply> HandleAsync(PluginCall call, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(call);

        var mode = _settings.Mode();
        var endpoint = new CheckoutComWebhookEndpoint(
            new CheckoutComWebhookReader(), _pages, mode, _settings.WebhookSecret(mode), _logger);
        return await endpoint.HandleAsync(call, ct);
    }

    /// <inheritdoc/>
    /// <exception cref="InvalidOperationException">A setting is missing or wrong.</exception>
    /// <exception cref="CheckoutComRefusalException">See <see cref="CheckoutComStoredCredentials"/>.</exception>
    /// <exception cref="CheckoutComApiException">Checkout.com refused a call or could not be reached.</exception>
    public async Task<CredentialCustomerResult> EnsureCustomerAsync(CredentialCustomerContext context, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        return await StoredCredentials().EnsureCustomerAsync(context, ct);
    }

    /// <inheritdoc/>
    /// <exception cref="InvalidOperationException">A setting is missing or wrong.</exception>
    /// <exception cref="ArgumentException">The return address is not an absolute https address.</exception>
    /// <exception cref="CheckoutComRefusalException">See <see cref="CheckoutComStoredCredentials"/>.</exception>
    /// <exception cref="CheckoutComApiException">Checkout.com refused a call or could not be reached.</exception>
    public async Task<SaveMethodSession> BeginSaveMethodAsync(SaveMethodContext context, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        return await StoredCredentials().BeginSaveMethodAsync(context, ct);
    }

    /// <inheritdoc/>
    /// <exception cref="InvalidOperationException">A setting is missing or wrong.</exception>
    /// <exception cref="CheckoutComApiException">Checkout.com refused a call or could not be reached.</exception>
    public async Task<SavedMethodResult> CompleteSaveMethodAsync(string sessionId, CancellationToken ct)
    {
        return await StoredCredentials().CompleteSaveMethodAsync(sessionId, ct);
    }

    /// <inheritdoc/>
    /// <exception cref="InvalidOperationException">A setting is missing or wrong.</exception>
    /// <exception cref="CheckoutComRefusalException">See <see cref="CheckoutComStoredCredentials"/>.</exception>
    /// <exception cref="CheckoutComApiException">Checkout.com refused a call or could not be reached.</exception>
    public async Task<StoredChargeResult> ChargeAsync(StoredChargeInstruction instruction, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        return await StoredCredentials().ChargeAsync(instruction, ct);
    }

    /// <inheritdoc/>
    /// <exception cref="InvalidOperationException">A setting is missing or wrong.</exception>
    /// <exception cref="CheckoutComApiException">Checkout.com refused a call or could not be reached.</exception>
    public async Task<StoredChargeLookup> FindChargeAsync(string customerRef, string idempotencyKey, CancellationToken ct)
    {
        return await StoredCredentials().FindChargeAsync(customerRef, idempotencyKey, ct);
    }

    /// <inheritdoc/>
    /// <exception cref="InvalidOperationException">A setting is missing or wrong.</exception>
    /// <exception cref="CheckoutComApiException">Checkout.com refused a call or could not be reached.</exception>
    public async Task<IReadOnlyList<SavedMethod>> ListMethodsAsync(string customerRef, CancellationToken ct)
    {
        return await StoredCredentials().ListMethodsAsync(customerRef, ct);
    }

    /// <inheritdoc/>
    /// <exception cref="InvalidOperationException">A setting is missing or wrong.</exception>
    /// <exception cref="CheckoutComRefusalException">The card is not one of the customer's.</exception>
    /// <exception cref="CheckoutComApiException">Checkout.com refused a call or could not be reached.</exception>
    public async Task SetDefaultMethodAsync(string customerRef, string methodRef, CancellationToken ct)
    {
        await StoredCredentials().SetDefaultMethodAsync(customerRef, methodRef, ct);
    }

    /// <inheritdoc/>
    /// <exception cref="InvalidOperationException">A setting is missing or wrong.</exception>
    /// <exception cref="CheckoutComRefusalException">The card is not one of the customer's.</exception>
    /// <exception cref="CheckoutComApiException">Checkout.com refused a call or could not be reached.</exception>
    public async Task RemoveMethodAsync(string customerRef, string methodRef, CancellationToken ct)
    {
        await StoredCredentials().RemoveMethodAsync(customerRef, methodRef, ct);
    }

    /// <summary>Builds the stored card behaviour for the mode and the currency the settings name.</summary>
    /// <returns>The behaviour, with a client for the key of the configured mode.</returns>
    /// <exception cref="InvalidOperationException">A setting is missing or wrong.</exception>
    private CheckoutComStoredCredentials StoredCredentials()
    {
        return new CheckoutComStoredCredentials(
            CreateClient(_settings.Mode()), _settings.Currency(), _settings.PageSettings(), _logger);
    }

    /// <summary>Gets the currency the setting names, if it is one the plugin charges in.</summary>
    /// <returns>The currency, or <see langword="null"/> when the setting names any other.</returns>
    private CheckoutComCurrency? ConfiguredCurrency()
    {
        return CheckoutComCurrencies.FromAlpha(_settings.CurrencyAlpha());
    }

    /// <summary>Builds the check that tells a page of the other mode from a page that never existed.</summary>
    /// <param name="mode">The mode the plugin is set to.</param>
    /// <returns>The check.</returns>
    private CheckoutComModeCheck ModeCheckFor(CheckoutComMode mode)
    {
        return new CheckoutComModeCheck(mode, () => CreateOtherModeClient(mode));
    }

    /// <summary>Gets the low-level client for the key of the other mode, when it can be built.</summary>
    /// <param name="mode">The mode the plugin is set to.</param>
    /// <returns>
    /// A configured <see cref="ICheckoutComApi"/>, or <see langword="null"/> when the other mode has no key saved
    /// that fits it, or an account prefix that is not valid: then no look in that mode is possible.
    /// </returns>
    private ICheckoutComApi? CreateOtherModeClient(CheckoutComMode mode)
    {
        var other = CheckoutComModes.Other(mode);
        return _settings.CanBuildClient(other) ? CreateClient(other) : null;
    }

    /// <summary>
    /// Gets the low-level client for the key of one mode. It holds no state beyond the key and the host, so it is built
    /// per call and a changed setting takes effect at once. This is the only place a client is built, and a key of the
    /// wrong mode is refused here, before any call.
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
