using System.Net;
using Hostpanel.Sdk.Base;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Exceptions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Application;

/// <summary>
/// Checkout.com payment gateway plugin. A payment is a hosted payments page the payer completes on Checkout.com's own page;
/// the plugin reads its state when the host asks for the status and refunds the payment on request. It has no webhook: the
/// SDK gives a callback no way to settle a payment, so settlement is the host's polling of
/// <see cref="GetStatusAsync"/>, which always reads Checkout.com's own state. It does not implement
/// <see cref="IPaymentCancelPlugin"/>: a hosted payments page that nobody pays lapses on Checkout.com's side without a call.
/// Configured from the admin Integrations page through the <c>integration:checkoutcom:*</c> settings.
/// </summary>
public sealed class CheckoutComPaymentGateway : PaymentGatewayBase, IPaymentPlugin
{
    /// <summary>The plugin id as declared in plugin.json.</summary>
    public const string PluginId = "checkoutcom";

    /// <summary>The currency used until an administrator picks another, so a fresh install charges nothing unexpected.</summary>
    private const string DefaultCurrency = "EUR";

    /// <summary>The <c>mode</c> setting value that selects the sandbox.</summary>
    private const string SandboxModeName = "sandbox";

    /// <summary>The <c>mode</c> setting value that selects the production environment.</summary>
    private const string ProductionModeName = "production";

    /// <summary>Structured logger, also passed through to the API client.</summary>
    private readonly ILogger<CheckoutComPaymentGateway> _logger;

    /// <summary>HTTP client used for every call to Checkout.com.</summary>
    private readonly HttpClient _http;

    /// <summary>Initializes the gateway; called by the plugin activator through its public constructor.</summary>
    /// <param name="configuration">Composed configuration carrying the integration settings.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="httpClientFactory">Factory for the outbound HTTP client.</param>
    public CheckoutComPaymentGateway(
        IConfiguration configuration,
        ILogger<CheckoutComPaymentGateway> logger,
        IHttpClientFactory httpClientFactory)
        : this(configuration, logger, httpClientFactory.CreateClient(PluginId))
    {
    }

    /// <summary>
    /// Test seam: initializes the gateway with an explicit HTTP client. Internal on purpose, so the activator only ever
    /// sees the factory constructor (a bare <see cref="HttpClient"/> is not registered for injection).
    /// </summary>
    /// <param name="configuration">Composed configuration carrying the integration settings.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="httpClient">HTTP client used for Checkout.com calls.</param>
    internal CheckoutComPaymentGateway(
        IConfiguration configuration,
        ILogger<CheckoutComPaymentGateway> logger,
        HttpClient httpClient)
        : base(PluginId, configuration, logger)
    {
        _logger = logger;
        _http = httpClient;
    }

    /// <inheritdoc/>
    public string CurrencyCode => ConfiguredCurrency().Numeric;

    /// <inheritdoc/>
    /// <exception cref="ArgumentOutOfRangeException">The amount is not above zero.</exception>
    /// <exception cref="ArgumentException">The return URL is not an absolute https address.</exception>
    /// <exception cref="InvalidOperationException">A setting is missing or wrong, or the secret key does not belong to the mode.</exception>
    /// <exception cref="CheckoutComApiException">Checkout.com refused the call, could not be reached, or named no page of its own.</exception>
    public async Task<PaymentSession> CreatePaymentAsync(PaymentInstruction instruction, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        if (instruction.AmountMinor <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(instruction), instruction.AmountMinor, "A payment amount must be positive.");
        }

        // https only: the payer is sent back to this address, so it must not travel in clear.
        if (!Uri.TryCreate(instruction.ReturnUrl, UriKind.Absolute, out var returnUri) || returnUri.Scheme != Uri.UriSchemeHttps)
        {
            throw new ArgumentException("The return URL must be an absolute https address.", nameof(instruction));
        }

        var currency = ConfiguredCurrency();
        var page = await CreateClient().CreatePaymentPageAsync(instruction, currency, ConfiguredPageSettings(), ct);

        // The payer is sent to whatever address Checkout.com names; only a Checkout.com address may be handed to the host.
        if (string.IsNullOrEmpty(page.Id) || page.RedirectUrl is not { } redirectUrl || !CheckoutComHosts.IsCheckoutHttpsUrl(redirectUrl))
        {
            throw new CheckoutComApiException(CheckoutComOperations.CreatePaymentPage, null, null);
        }

        return new PaymentSession(page.Id, redirectUrl);
    }

    /// <inheritdoc/>
    /// <exception cref="InvalidOperationException">Checkout.com does not know the page under the key of the mode, but does under the other mode's key, or the secret key is missing or does not belong to the mode.</exception>
    /// <exception cref="CheckoutComApiException">Checkout.com refused the call, or the look under the other mode's key, for a reason other than a missing page, or could not be reached.</exception>
    public async Task<GatewayPaymentStatus> GetStatusAsync(string gatewayOrderId, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gatewayOrderId);
        var client = CreateClient();

        CheckoutComPaymentPage page;
        try
        {
            page = await client.GetPaymentPageAsync(gatewayOrderId, ct);
        }
        catch (CheckoutComApiException ex) when (ex.Status == HttpStatusCode.NotFound)
        {
            await ThrowWhenInTheOtherModeAsync(gatewayOrderId, ct);

            // The page is unknown to Checkout.com: treated as declined, like a page that never completed.
            return new GatewayPaymentStatus(GatewayPaymentState.Declined, null, nameof(HttpStatusCode.NotFound));
        }

        return await ReadStatusAsync(client, page, gatewayOrderId, ct);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// This overload carries no refund id, so every call gets a fresh <c>Cko-Idempotency-Key</c>: two refunds of the same
    /// amount are both legitimate. The host calls <see cref="RefundAsync(RefundInstruction, CancellationToken)"/> instead.
    /// </remarks>
    public async Task<string> RefundAsync(string gatewayOrderId, long amountMinor, CancellationToken ct)
    {
        return await RefundCoreAsync(gatewayOrderId, amountMinor, CheckoutComRequestIds.ForRefund(), null, ct);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The host's <see cref="RefundInstruction.RefundId"/> becomes the <c>Cko-Idempotency-Key</c> and the reference of the
    /// refund. A retry first looks the reference up among the actions of the payment and answers the id of the refund found,
    /// so it never refunds twice even long after Checkout.com has forgotten the key. When the total refunded already covers
    /// this refund and no action carries the reference, the retry cannot be told from a new refund and nothing is sent.
    /// </remarks>
    public async Task<string> RefundAsync(RefundInstruction instruction, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(instruction);

        // A blank id would protect nothing, so it is refused before any call.
        ArgumentException.ThrowIfNullOrWhiteSpace(instruction.RefundId);
        ArgumentOutOfRangeException.ThrowIfNegative(instruction.AlreadyRefundedMinor);
        return await RefundCoreAsync(
            instruction.GatewayOrderId,
            instruction.AmountMinor,
            CheckoutComRequestIds.ForRefund(instruction.RefundId),
            instruction.AlreadyRefundedMinor,
            ct);
    }

    /// <summary>Finds an approved refund action among the actions of a payment by the reference it was made under.</summary>
    /// <param name="actions">The actions of the payment.</param>
    /// <param name="reference">The reference the refund was made under.</param>
    /// <returns>The id of the earlier refund, or <see langword="null"/> when none was made or an approved one has no id.</returns>
    private static string? FindEarlierRefund(IReadOnlyList<CheckoutComAction> actions, string reference)
    {
        return actions
            .FirstOrDefault(a => a.Approved
                && a.Reference == reference
                && CheckoutComWire.Parse(a.Type, CheckoutComActionType.Unknown) == CheckoutComActionType.Refund
                && !string.IsNullOrEmpty(a.Id))
            ?.Id;
    }

    /// <summary>Finds the payment made on a page that is to be refunded.</summary>
    /// <param name="page">The page as Checkout.com reports it.</param>
    /// <param name="requestedId">The page id the host asked about.</param>
    /// <returns>The id of the payment made on the page.</returns>
    /// <exception cref="InvalidOperationException">The answer is for another page, or no payment was made on the page.</exception>
    private static string SettledPaymentId(CheckoutComPaymentPage page, string requestedId)
    {
        if (!page.IsFor(requestedId))
        {
            throw new InvalidOperationException("Checkout.com: the answer is not for the payment page that was asked for, so it cannot be refunded.");
        }

        if (CheckoutComWire.Parse(page.Status, CheckoutComPageStatus.Unknown) != CheckoutComPageStatus.PaymentReceived
            || string.IsNullOrEmpty(page.PaymentId))
        {
            throw new InvalidOperationException("Checkout.com: no payment was made on the page, so it cannot be refunded.");
        }

        return page.PaymentId;
    }

    /// <summary>Gets the name of a mode as the <c>mode</c> setting writes it.</summary>
    /// <param name="mode">The mode.</param>
    /// <returns>The name.</returns>
    private static string ModeName(CheckoutComMode mode)
    {
        return mode == CheckoutComMode.Sandbox ? SandboxModeName : ProductionModeName;
    }

    /// <summary>Gets the setting key that holds the secret key of a mode.</summary>
    /// <param name="mode">The mode.</param>
    /// <returns>The setting key.</returns>
    private static string SecretKeySetting(CheckoutComMode mode)
    {
        return mode == CheckoutComMode.Sandbox ? CheckoutComConfigKeys.SandboxSecretKey : CheckoutComConfigKeys.ProductionSecretKey;
    }

    /// <summary>
    /// Reads the state of a page the host asked about. A page is declined when it expired, pending while no payment was made
    /// on it, and otherwise the state of the payment made on it. Every answer is first checked to be for what was asked.
    /// </summary>
    /// <param name="client">The client to ask with.</param>
    /// <param name="page">The page as Checkout.com reports it.</param>
    /// <param name="requestedId">The page id the host asked about.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The mapped status.</returns>
    /// <exception cref="CheckoutComApiException">Checkout.com refused the look at the payment, or could not be reached.</exception>
    private async Task<GatewayPaymentStatus> ReadStatusAsync(ICheckoutComApi client, CheckoutComPaymentPage page, string requestedId, CancellationToken ct)
    {
        if (!page.IsFor(requestedId))
        {
            _logger.LogWarning(
                "Checkout.com payment page {PageId} was asked for but the answer is for another page, so it is reported as pending",
                requestedId);
            return new GatewayPaymentStatus(GatewayPaymentState.Pending, null, page.Status);
        }

        var status = CheckoutComWire.Parse(page.Status, CheckoutComPageStatus.Unknown);
        if (status == CheckoutComPageStatus.Expired)
        {
            return new GatewayPaymentStatus(GatewayPaymentState.Declined, null, page.Status);
        }

        if (status != CheckoutComPageStatus.PaymentReceived)
        {
            return new GatewayPaymentStatus(GatewayPaymentState.Pending, null, page.Status);
        }

        if (string.IsNullOrEmpty(page.PaymentId))
        {
            _logger.LogWarning(
                "Checkout.com payment page {PageId} reads {Status} but names no payment, so it is reported as pending",
                requestedId,
                status);
            return new GatewayPaymentStatus(GatewayPaymentState.Pending, null, page.Status);
        }

        return CheckoutComPaymentStatusMapper.Map(await client.GetPaymentAsync(page.PaymentId, ct), page.PaymentId, _logger);
    }

    /// <summary>Refunds the payment made on a hosted payments page.</summary>
    /// <param name="gatewayOrderId">The payment page id.</param>
    /// <param name="amountMinor">The amount in minor units.</param>
    /// <param name="requestId">The id of the refund: the idempotency key and the reference of the refund action.</param>
    /// <param name="alreadyRefundedMinor">What the host has recorded as refunded before this refund, or <see langword="null"/> when the caller has no retry to protect.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The id of the refund action; the same one on a repeat under the same request id.</returns>
    /// <exception cref="ArgumentException"><paramref name="gatewayOrderId"/> is empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="amountMinor"/> is not above zero.</exception>
    /// <exception cref="InvalidOperationException">The answer is for another page or payment, the payment is not paid, the total refunded cannot be read, or a retry cannot be told from a new refund.</exception>
    /// <exception cref="CheckoutComApiException">Checkout.com refused the refund or could not be reached, or the refund did not happen.</exception>
    private async Task<string> RefundCoreAsync(string gatewayOrderId, long amountMinor, string requestId, long? alreadyRefundedMinor, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gatewayOrderId);
        if (amountMinor <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amountMinor), amountMinor, "A refund amount must be positive.");
        }

        var client = CreateClient();
        var paymentId = SettledPaymentId(await client.GetPaymentPageAsync(gatewayOrderId, ct), gatewayOrderId);
        var payment = await client.GetPaymentAsync(paymentId, ct);
        if (!payment.IsFor(paymentId))
        {
            throw new InvalidOperationException("Checkout.com: the answer is not for the payment that was asked for, so it cannot be refunded.");
        }

        if (!CheckoutComPaymentStates.IsPaid(CheckoutComWire.Parse(payment.Status, CheckoutComPaymentStatus.Unknown)))
        {
            throw new InvalidOperationException("Checkout.com: the payment is not paid, so it cannot be refunded.");
        }

        if (alreadyRefundedMinor is { } already)
        {
            var earlier = await FindEarlierRefundAsync(client, payment, paymentId, requestId, already, amountMinor, ct);
            if (earlier is not null)
            {
                return earlier;
            }
        }

        var refund = await client.CreateRefundAsync(paymentId, amountMinor, requestId, ct);
        if (string.IsNullOrEmpty(refund.ActionId))
        {
            _logger.LogWarning("Checkout.com refund of payment {PaymentId} came back without a refund id", paymentId);
            throw new CheckoutComApiException(CheckoutComOperations.CreateRefund, null, null);
        }

        return refund.ActionId;
    }

    /// <summary>
    /// Looks for a refund already made under a request id, which is the answer of a retry. The total refunded must be readable
    /// first: without it a retry cannot be told from a new refund, so nothing is sent.
    /// </summary>
    /// <param name="client">The client to ask with.</param>
    /// <param name="payment">The payment as Checkout.com reports it.</param>
    /// <param name="paymentId">The payment id.</param>
    /// <param name="requestId">The id of the refund.</param>
    /// <param name="alreadyRefundedMinor">What the host recorded as refunded before this refund.</param>
    /// <param name="amountMinor">The amount of this refund.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The id of the earlier refund, or <see langword="null"/> when none was made and the refund may be sent.</returns>
    /// <exception cref="InvalidOperationException">The total refunded cannot be read, or it already covers this refund and no earlier refund carries the id.</exception>
    private static async Task<string?> FindEarlierRefundAsync(
        ICheckoutComApi client,
        CheckoutComPayment payment,
        string paymentId,
        string requestId,
        long alreadyRefundedMinor,
        long amountMinor,
        CancellationToken ct)
    {
        var refunded = payment.RefundedMinor;
        if (refunded is null or < 0)
        {
            throw new InvalidOperationException("Checkout.com: the total refunded of the payment cannot be read, so the refund was not sent.");
        }

        var earlier = FindEarlierRefund(await client.ListActionsAsync(paymentId, ct), requestId);
        if (earlier is not null)
        {
            return earlier;
        }

        // Failing closed: the total says this refund, or a refund of the same size, was already made, and refunding again could pay the payer twice.
        if (refunded.Value - alreadyRefundedMinor >= amountMinor)
        {
            throw new InvalidOperationException("Checkout.com: the payment is already refunded by this amount and no refund carries this id, so a retry cannot be told from a new refund.");
        }

        return null;
    }

    /// <summary>
    /// Called when Checkout.com does not know a page under the key of the current mode. If the key of the other mode is saved
    /// and Checkout.com knows the page under it, the page was made in the other mode, which is a setup mistake the
    /// administrator must see, not a payment that never completed. Only a missing page under the other key counts as "not
    /// there"; any other answer (a refused key, a rate limit, an outage, a timeout) is raised, since the question was not
    /// answered.
    /// </summary>
    /// <param name="pageId">The payment page id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the check is done.</returns>
    /// <exception cref="InvalidOperationException">The page exists under the other mode's key.</exception>
    /// <exception cref="CheckoutComApiException">Checkout.com refused the look under the other key for a reason other than a missing page, or could not be reached.</exception>
    private async Task ThrowWhenInTheOtherModeAsync(string pageId, CancellationToken ct)
    {
        var mode = ConfiguredMode();
        var other = mode == CheckoutComMode.Sandbox ? CheckoutComMode.Production : CheckoutComMode.Sandbox;
        if (!HasUsableSecretKey(other))
        {
            return;
        }

        try
        {
            await CreateClient(other).GetPaymentPageAsync(pageId, ct);
        }
        catch (CheckoutComApiException ex) when (ex.Status == HttpStatusCode.NotFound)
        {
            return;
        }

        throw new InvalidOperationException(
            $"Checkout.com: the payment page exists in {ModeName(other)} mode, but the plugin is set to {ModeName(mode)} mode. Set the 'mode' setting to match the payment.");
    }

    /// <summary>Gets the low-level client for the plugin's current mode.</summary>
    /// <returns>A configured <see cref="ICheckoutComApi"/>.</returns>
    /// <exception cref="InvalidOperationException">The mode setting is not understood, or the key of the mode is missing or does not belong to it.</exception>
    private ICheckoutComApi CreateClient()
    {
        return CreateClient(ConfiguredMode());
    }

    /// <summary>
    /// Gets the low-level client for the key of one mode. It holds no state beyond the key and the host, so it is built per
    /// call and a changed setting takes effect at once. This is the only place a client is built, and a key of the wrong
    /// mode is refused here, before any call.
    /// </summary>
    /// <param name="mode">The mode whose key authorises the calls.</param>
    /// <returns>A configured <see cref="ICheckoutComApi"/>.</returns>
    /// <exception cref="InvalidOperationException">The key of the mode is missing or does not belong to the mode, or the account prefix is not valid.</exception>
    private ICheckoutComApi CreateClient(CheckoutComMode mode)
    {
        var settingKey = SecretKeySetting(mode);
        var secretKey = ConfiguredSecretKey(mode)
            ?? throw new InvalidOperationException($"Checkout.com: '{settingKey}' setting is required.");

        // A production key in sandbox mode (or the reverse) is refused before any call; the message names the setting, never the key.
        if (!CheckoutComApiKeys.Matches(mode, secretKey))
        {
            throw new InvalidOperationException($"Checkout.com: the '{settingKey}' setting must be a secret key starting with '{CheckoutComApiKeys.Prefix(mode)}'{WrongModeHint(mode)}.");
        }

        return new CheckoutComApiClient(_http, CheckoutComHosts.ApiBaseAddress(mode, ConfiguredAccountPrefix()), secretKey, _logger);
    }

    /// <summary>Gets the part of the key refusal message that tells a production key from a sandbox one.</summary>
    /// <param name="mode">The mode.</param>
    /// <returns>The hint, empty for the sandbox, whose prefix is unmistakable.</returns>
    private static string WrongModeHint(CheckoutComMode mode)
    {
        return mode == CheckoutComMode.Production ? $" and not '{CheckoutComApiKeys.Prefix(CheckoutComMode.Sandbox)}'" : string.Empty;
    }

    /// <summary>Tells whether the secret key of a mode is saved and has the shape of that mode's key.</summary>
    /// <param name="mode">The mode.</param>
    /// <returns><see langword="true"/> when a client for the mode can be built.</returns>
    private bool HasUsableSecretKey(CheckoutComMode mode)
    {
        var secretKey = ConfiguredSecretKey(mode);
        return secretKey is not null && CheckoutComApiKeys.Matches(mode, secretKey);
    }

    /// <summary>Reads the secret key of a mode, without the spaces a pasted key often carries.</summary>
    /// <param name="mode">The mode.</param>
    /// <returns>The trimmed key, or <see langword="null"/> when the setting is empty.</returns>
    private string? ConfiguredSecretKey(CheckoutComMode mode)
    {
        return Optional(SecretKeySetting(mode));
    }

    /// <summary>Reads a setting, trimmed.</summary>
    /// <param name="key">The setting key.</param>
    /// <returns>The trimmed value, or <see langword="null"/> when the setting is empty.</returns>
    private string? Optional(string key)
    {
        var value = GetConfig(key)?.Trim();
        return string.IsNullOrEmpty(value) ? null : value;
    }

    /// <summary>Reads the <c>mode</c> setting; an empty one means the sandbox, so a half-configured plugin moves no real money.</summary>
    /// <returns>The mode.</returns>
    /// <exception cref="InvalidOperationException">The setting holds something other than <c>sandbox</c> or <c>production</c>.</exception>
    private CheckoutComMode ConfiguredMode()
    {
        var raw = Optional(CheckoutComConfigKeys.Mode);
        if (raw is null)
        {
            return CheckoutComMode.Sandbox;
        }

        return raw.ToLowerInvariant() switch
        {
            SandboxModeName => CheckoutComMode.Sandbox,
            ProductionModeName => CheckoutComMode.Production,
            _ => throw new InvalidOperationException($"Checkout.com: the 'mode' setting must be '{SandboxModeName}' or '{ProductionModeName}'."),
        };
    }

    /// <summary>Reads the <c>currency</c> setting, defaulting to euros.</summary>
    /// <returns>The currency.</returns>
    /// <exception cref="InvalidOperationException">The setting names a currency the plugin does not charge in.</exception>
    private CheckoutComCurrency ConfiguredCurrency()
    {
        var alpha = Optional(CheckoutComConfigKeys.Currency) ?? DefaultCurrency;
        return CheckoutComCurrencies.FromAlpha(alpha)
            ?? throw new InvalidOperationException($"Checkout.com: '{alpha}' is not a currency this plugin charges in.");
    }

    /// <summary>Reads the optional <c>account_prefix</c> setting.</summary>
    /// <returns>The prefix, or <see langword="null"/> when the shared API host is used.</returns>
    /// <exception cref="InvalidOperationException">The setting is not made of lower case letters and digits.</exception>
    private string? ConfiguredAccountPrefix()
    {
        var prefix = Optional(CheckoutComConfigKeys.AccountPrefix);
        if (prefix is not null && !CheckoutComHosts.IsValidAccountPrefix(prefix))
        {
            throw new InvalidOperationException($"Checkout.com: the '{CheckoutComConfigKeys.AccountPrefix}' setting must be lower case letters and digits only.");
        }

        return prefix;
    }

    /// <summary>Reads the optional account settings that go into every payment page request.</summary>
    /// <returns>The processing channel and the billing country, each <see langword="null"/> when not set.</returns>
    /// <exception cref="InvalidOperationException">The billing country is not a two letter country code.</exception>
    private CheckoutComPageSettings ConfiguredPageSettings()
    {
        var country = Optional(CheckoutComConfigKeys.BillingCountry);
        if (country is not null && !CheckoutComCountries.IsAlpha2(country))
        {
            throw new InvalidOperationException($"Checkout.com: the '{CheckoutComConfigKeys.BillingCountry}' setting must be a two letter country code.");
        }

        return new CheckoutComPageSettings(Optional(CheckoutComConfigKeys.ProcessingChannelId), country?.ToUpperInvariant());
    }
}
