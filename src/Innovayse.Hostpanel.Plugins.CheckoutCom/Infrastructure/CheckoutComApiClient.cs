using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Http;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Dtos;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure;

/// <summary>
/// Low-level HTTP client for the Checkout.com calls this plugin uses: hosted payments pages, payment details, the
/// actions list and refunds. It turns every failure into a <see cref="CheckoutComApiException"/> and never logs or
/// reports the secret key or a response body. Through <see cref="PluginHttp"/> an answer is read only up to
/// <see cref="MaxResponseBytes"/>, a call has <see cref="RequestTimeout"/> on its clock, and an answer is believed only
/// when it comes from the host that was called.
/// </summary>
internal sealed class CheckoutComApiClient : ICheckoutComApi
{
    /// <summary>
    /// The most bytes of an answer the client reads, for a success and for a failure alike; the answers it expects are
    /// a few kilobytes at most.
    /// </summary>
    public const int MaxResponseBytes = 1024 * 1024;

    /// <summary>The first HTTP status that means Checkout.com failed on its own side.</summary>
    private const int FirstServerErrorStatus = 500;

    /// <summary>The scheme the secret key is sent under.</summary>
    private const string BearerScheme = "Bearer";

    /// <summary>The header that makes a repeated refund a no-op at Checkout.com.</summary>
    private const string IdempotencyHeader = "Cko-Idempotency-Key";

    /// <summary>The media type of every request and answer.</summary>
    private const string JsonMediaType = "application/json";

    /// <summary>The warning for a refused call whose answer names no error type.</summary>
    private const string RefusalTemplate = "Checkout.com {Operation} answered HTTP {Status}";

    /// <summary>The warning for a refused call whose answer names an error type.</summary>
    private const string RefusalWithTypeTemplate = RefusalTemplate + " {ErrorType}";

    /// <summary>The warning for a call that took longer than <see cref="RequestTimeout"/>.</summary>
    private const string TimeoutTemplate = "Checkout.com {Operation} timed out";

    /// <summary>The warning for a call that did not complete; it names the fault, never the transport's words.</summary>
    private const string TransportTemplate = "Checkout.com {Operation} could not be reached: {Reason}";

    /// <summary>The warning for an answer that came from another address than the one called.</summary>
    private const string UnexpectedHostTemplate =
        "Checkout.com {Operation} was answered from a host that was not called";

    /// <summary>The longest one call may take, to its headers and again to its whole body, before a timeout.</summary>
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);

    /// <summary>HTTP client used for every call to Checkout.com.</summary>
    private readonly HttpClient _http;

    /// <summary>The API host of the environment the key belongs to.</summary>
    private readonly Uri _baseAddress;

    /// <summary>The secret key every call is authorised with; never written to a log or an exception message.</summary>
    private readonly string _secretKey;

    /// <summary>Structured logger; the key and bodies are never logged.</summary>
    private readonly ILogger _logger;

    /// <summary>Sends the calls, reads the answers within a limit and checks where an answer came from.</summary>
    private readonly PluginHttp _pluginHttp;

    /// <summary>Initializes the client.</summary>
    /// <param name="http">HTTP client used for every call.</param>
    /// <param name="baseAddress">
    /// The API host of the environment, from <see cref="CheckoutComHosts.ApiBaseAddress"/>.
    /// </param>
    /// <param name="secretKey">The Checkout.com secret key, sandbox or production.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="time">The clock the timeout of a call runs on, handed to <see cref="PluginHttp"/>.</param>
    public CheckoutComApiClient(HttpClient http, Uri baseAddress, string secretKey, ILogger logger, TimeProvider time)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(secretKey);

        _http = http;
        _baseAddress = baseAddress;
        _secretKey = secretKey;
        _logger = logger;
        _pluginHttp = new PluginHttp(time);
    }

    /// <inheritdoc/>
    /// <exception cref="CheckoutComApiException">Checkout.com refused the call or could not be reached.</exception>
    public async Task<CheckoutComPaymentPage> CreatePaymentPageAsync(
        PaymentInstruction instruction,
        CheckoutComCurrency currency,
        CheckoutComPageSettings settings,
        CancellationToken ct)
    {
        var body = JsonSerializer.Serialize(CheckoutComPaymentPageRequestWire.For(instruction, currency, settings));
        var operation = CheckoutComOperations.CreatePaymentPage;
        var text = await SendAsync(HttpMethod.Post, CheckoutComEndpoints.HostedPayments, operation, body, null, ct);
        return Read<CheckoutComPaymentPageWire>(text, operation).ToDomain();
    }

    /// <inheritdoc/>
    /// <exception cref="CheckoutComApiException">Checkout.com refused the call or could not be reached.</exception>
    public async Task<CheckoutComPaymentPage?> GetPaymentPageAsync(string pageId, CancellationToken ct)
    {
        var operation = CheckoutComOperations.GetPaymentPage;
        var path = CheckoutComEndpoints.HostedPayment(pageId);
        try
        {
            var text = await SendAsync(HttpMethod.Get, path, operation, null, null, ct);
            return Read<CheckoutComPaymentPageWire>(text, operation).ToDomain();
        }
        catch (CheckoutComApiException ex) when (ex.Kind == CheckoutComFailureKind.NotFound)
        {
            return null;
        }
    }

    /// <inheritdoc/>
    /// <exception cref="CheckoutComApiException">Checkout.com refused the call or could not be reached.</exception>
    public async Task<CheckoutComPayment> GetPaymentAsync(string paymentId, CancellationToken ct)
    {
        var operation = CheckoutComOperations.GetPayment;
        var text = await SendAsync(HttpMethod.Get, CheckoutComEndpoints.Payment(paymentId), operation, null, null, ct);
        return Read<CheckoutComPaymentWire>(text, operation).ToDomain();
    }

    /// <inheritdoc/>
    /// <exception cref="CheckoutComApiException">Checkout.com refused the call or could not be reached.</exception>
    public async Task<IReadOnlyList<CheckoutComAction>> ListActionsAsync(string paymentId, CancellationToken ct)
    {
        var operation = CheckoutComOperations.ListActions;
        var text = await SendAsync(HttpMethod.Get, CheckoutComEndpoints.Actions(paymentId), operation, null, null, ct);
        return Read<List<CheckoutComActionWire?>>(text, operation)
            .OfType<CheckoutComActionWire>()
            .Select(action => action.ToDomain())
            .ToList();
    }

    /// <inheritdoc/>
    /// <exception cref="CheckoutComApiException">Checkout.com refused the call or could not be reached.</exception>
    /// <exception cref="FormatException">The request id is not a valid header value; nothing is sent.</exception>
    public async Task<CheckoutComRefund> CreateRefundAsync(
        string paymentId,
        long amountMinor,
        string requestId,
        CancellationToken ct)
    {
        var body = JsonSerializer.Serialize(new CheckoutComRefundRequestWire(amountMinor, requestId));
        var operation = CheckoutComOperations.CreateRefund;
        var path = CheckoutComEndpoints.Refunds(paymentId);
        var text = await SendAsync(HttpMethod.Post, path, operation, body, requestId, ct);
        return Read<CheckoutComRefundWire>(text, operation).ToDomain();
    }

    /// <inheritdoc/>
    /// <exception cref="CheckoutComApiException">Checkout.com refused the call or could not be reached.</exception>
    /// <exception cref="FormatException">The request id is not a valid header value; nothing is sent.</exception>
    public async Task<CheckoutComVoid> CreateVoidAsync(string paymentId, string requestId, CancellationToken ct)
    {
        var body = JsonSerializer.Serialize(new CheckoutComVoidRequestWire(requestId));
        var operation = CheckoutComOperations.CreateVoid;
        var path = CheckoutComEndpoints.Voids(paymentId);
        var text = await SendAsync(HttpMethod.Post, path, operation, body, requestId, ct);
        return Read<CheckoutComVoidWire>(text, operation).ToDomain();
    }

    /// <inheritdoc/>
    /// <exception cref="CheckoutComApiException">Checkout.com refused the call or could not be reached.</exception>
    public async Task<CheckoutComPaymentPage> CreateCardSavePageAsync(
        string customerId,
        string reference,
        string returnUrl,
        CheckoutComCurrency currency,
        CheckoutComPageSettings settings,
        CancellationToken ct)
    {
        var request = CheckoutComPaymentPageRequestWire.ForCardSave(customerId, reference, returnUrl, currency, settings);
        var operation = CheckoutComOperations.CreatePaymentPage;
        var text = await SendAsync(
            HttpMethod.Post, CheckoutComEndpoints.HostedPayments, operation, JsonSerializer.Serialize(request), null, ct);
        return Read<CheckoutComPaymentPageWire>(text, operation).ToDomain();
    }

    /// <inheritdoc/>
    /// <exception cref="CheckoutComApiException">Checkout.com refused the call or could not be reached.</exception>
    public async Task<string?> CreateCustomerAsync(
        string email,
        string? name,
        string clientReference,
        CancellationToken ct)
    {
        var body = JsonSerializer.Serialize(new CheckoutComCreateCustomerRequestWire(email, name, new CheckoutComClientMetadataWire(clientReference)));
        var operation = CheckoutComOperations.CreateCustomer;
        var text = await SendAsync(HttpMethod.Post, CheckoutComEndpoints.Customers, operation, body, null, ct);
        return Read<CheckoutComCreatedWire>(text, operation).Id;
    }

    /// <inheritdoc/>
    /// <exception cref="CheckoutComApiException">Checkout.com refused the call or could not be reached.</exception>
    public async Task<CheckoutComCustomer?> GetCustomerAsync(string customerId, CancellationToken ct)
    {
        var operation = CheckoutComOperations.GetCustomer;
        try
        {
            var text = await SendAsync(
                HttpMethod.Get, CheckoutComEndpoints.Customer(customerId), operation, null, null, ct);
            return Read<CheckoutComCustomerDetailsWire>(text, operation).ToDomain();
        }
        catch (CheckoutComApiException ex) when (ex.Kind == CheckoutComFailureKind.NotFound)
        {
            return null;
        }
    }

    /// <inheritdoc/>
    /// <exception cref="CheckoutComApiException">Checkout.com refused the call or could not be reached.</exception>
    public async Task SetDefaultInstrumentAsync(string customerId, string instrumentId, CancellationToken ct)
    {
        var body = JsonSerializer.Serialize(new CheckoutComDefaultInstrumentRequestWire(instrumentId));
        await SendAsync(
            HttpMethod.Patch,
            CheckoutComEndpoints.Customer(customerId),
            CheckoutComOperations.SetDefaultInstrument,
            body,
            null,
            ct);
    }

    /// <inheritdoc/>
    /// <exception cref="CheckoutComApiException">Checkout.com refused the call or could not be reached.</exception>
    public async Task DeleteInstrumentAsync(string instrumentId, CancellationToken ct)
    {
        await SendAsync(
            HttpMethod.Delete,
            CheckoutComEndpoints.Instrument(instrumentId),
            CheckoutComOperations.DeleteInstrument,
            null,
            null,
            ct);
    }

    /// <inheritdoc/>
    /// <exception cref="CheckoutComApiException">Checkout.com refused the call or could not be reached.</exception>
    /// <exception cref="FormatException">The idempotency key is not a valid header value; nothing is sent.</exception>
    public async Task<CheckoutComCharge> CreateChargeAsync(
        string customerId,
        string instrumentId,
        long amountMinor,
        CheckoutComCurrency currency,
        string idempotencyKey,
        string description,
        string? returnUrl,
        string? processingChannelId,
        CancellationToken ct)
    {
        var request = new CheckoutComChargeRequestWire(
            new CheckoutComStoredSourceWire(instrumentId),
            new CheckoutComCustomerWire(null, customerId),
            amountMinor,
            currency.Alpha,
            idempotencyKey,
            description,
            processingChannelId,
            returnUrl,
            returnUrl);
        var operation = CheckoutComOperations.CreateCharge;
        var text = await SendAsync(
            HttpMethod.Post,
            CheckoutComEndpoints.Payments,
            operation,
            JsonSerializer.Serialize(request),
            idempotencyKey,
            ct);
        return Read<CheckoutComChargeWire>(text, operation).ToDomain();
    }

    /// <inheritdoc/>
    /// <exception cref="CheckoutComApiException">Checkout.com refused the call or could not be reached.</exception>
    public async Task<IReadOnlyList<CheckoutComPayment>> FindPaymentsByReferenceAsync(
        string reference,
        CancellationToken ct)
    {
        var operation = CheckoutComOperations.FindPaymentsByReference;
        var text = await SendAsync(
            HttpMethod.Get, CheckoutComEndpoints.PaymentsByReference(reference), operation, null, null, ct);
        return (Read<CheckoutComPaymentListWire>(text, operation).Data ?? [])
            .OfType<CheckoutComPaymentWire>()
            .Select(payment => payment.ToDomain())
            .ToList();
    }

    /// <inheritdoc/>
    /// <exception cref="CheckoutComApiException">Checkout.com refused the call or could not be reached.</exception>
    public async Task<IReadOnlyList<CheckoutComDispute>> ListDisputesAsync(string paymentId, CancellationToken ct)
    {
        var operation = CheckoutComOperations.ListDisputes;
        var text = await SendAsync(
            HttpMethod.Get, CheckoutComEndpoints.DisputesOfPayment(paymentId), operation, null, null, ct);
        return (Read<CheckoutComDisputeListWire>(text, operation).Data ?? [])
            .OfType<CheckoutComDisputeWire>()
            .Select(dispute => dispute.ToDomain())
            .ToList();
    }

    /// <summary>Sends an authorised call and returns the body of a success answer.</summary>
    /// <param name="method">The HTTP method.</param>
    /// <param name="path">The path below the API host.</param>
    /// <param name="operation">What is being done, for the error message.</param>
    /// <param name="jsonBody">The JSON body, or <see langword="null"/> for none.</param>
    /// <param name="idempotencyKey">The <c>Cko-Idempotency-Key</c>, or <see langword="null"/> for none.</param>
    /// <param name="ct">
    /// Cancellation token of the caller; a cancellation the caller asked for stays a cancellation.
    /// </param>
    /// <returns>The response body text.</returns>
    /// <exception cref="CheckoutComApiException">
    /// Checkout.com answered with a failure status, answered from another host, answered with more than
    /// <see cref="MaxResponseBytes"/>, or could not be reached in time.
    /// </exception>
    /// <exception cref="FormatException">The idempotency key is not a valid header value; nothing is sent.</exception>
    private async Task<string> SendAsync(
        HttpMethod method,
        string path,
        string operation,
        string? jsonBody,
        string? idempotencyKey,
        CancellationToken ct)
    {
        var address = new Uri(_baseAddress, path);
        using var request = new HttpRequestMessage(method, address);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(JsonMediaType));
        request.Headers.Authorization = new AuthenticationHeaderValue(BearerScheme, _secretKey);
        if (idempotencyKey is not null)
        {
            // Add, not TryAddWithoutValidation: a key that is not accepted must stop the refund, not send it without
            // the protection the key gives.
            request.Headers.Add(IdempotencyHeader, idempotencyKey);
        }

        if (jsonBody is not null)
        {
            request.Content = new StringContent(jsonBody, Encoding.UTF8, JsonMediaType);
        }

        HttpStatusCode? status = null;
        try
        {
            using var response = await _pluginHttp.SendAsync(_http, request, RequestTimeout, ct);
            status = response.StatusCode;
            PluginHttp.EnsureFinalHost(response, address);
            var bytes = await _pluginHttp.ReadBoundedAsync(response, MaxResponseBytes, RequestTimeout, ct);
            var text = Encoding.UTF8.GetString(bytes);
            if (response.IsSuccessStatusCode)
            {
                return text;
            }

            throw Failure(operation, response.StatusCode, text);
        }
        catch (PluginHttpException ex)
        {
            throw Translate(ex, operation, status);
        }
    }

    /// <summary>
    /// Turns a fault of <see cref="PluginHttp"/> into the exception of this plugin. This is the one place the faults
    /// are mapped. The cause is dropped: it names nothing the message needs, and a network exception can carry parts of
    /// the request.
    /// </summary>
    /// <param name="fault">The fault.</param>
    /// <param name="operation">What was being done.</param>
    /// <param name="status">
    /// The HTTP status of the answer when its headers had arrived, or <see langword="null"/> when they had not.
    /// </param>
    /// <returns>The exception to throw.</returns>
    private CheckoutComApiException Translate(PluginHttpException fault, string operation, HttpStatusCode? status)
    {
        switch (fault.Fault)
        {
            case PluginHttpFault.TooLarge:
                return new CheckoutComApiException(operation, CheckoutComFailureKind.TooLarge, status);
            case PluginHttpFault.UnexpectedHost:
                _logger.LogWarning(UnexpectedHostTemplate, operation);
                return new CheckoutComApiException(operation, CheckoutComFailureKind.RedirectedAway, status);
            case PluginHttpFault.TimedOut:
                _logger.LogWarning(TimeoutTemplate, operation);
                return new CheckoutComApiException(operation, CheckoutComFailureKind.Timeout);
            default:
                _logger.LogWarning(TransportTemplate, operation, fault.Fault);
                return new CheckoutComApiException(operation, CheckoutComFailureKind.Transport);
        }
    }

    /// <summary>Builds the exception for a failure answer, taking only a bounded error type from the body.</summary>
    /// <param name="operation">What was being done.</param>
    /// <param name="status">The HTTP status.</param>
    /// <param name="text">The response body text; read for the error type and discarded.</param>
    /// <returns>The exception.</returns>
    private CheckoutComApiException Failure(string operation, HttpStatusCode status, string text)
    {
        string? errorType = null;
        try
        {
            errorType = JsonSerializer.Deserialize<CheckoutComErrorWire>(text)?.Bounded();
        }
        catch (JsonException)
        {
            // An HTML or empty error page: the status alone is reported.
        }

        if (errorType is null)
        {
            _logger.LogWarning(RefusalTemplate, operation, (int)status);
        }
        else
        {
            _logger.LogWarning(RefusalWithTypeTemplate, operation, (int)status, errorType);
        }

        return new CheckoutComApiException(operation, FailureKindOf(status), status, errorType);
    }

    /// <summary>Tells which kind of failure an HTTP status is, so a retry later differs from a refusal.</summary>
    /// <param name="status">The HTTP status of a failure answer.</param>
    /// <returns>The kind.</returns>
    private static CheckoutComFailureKind FailureKindOf(HttpStatusCode status)
    {
        return status switch
        {
            HttpStatusCode.NotFound => CheckoutComFailureKind.NotFound,
            HttpStatusCode.TooManyRequests => CheckoutComFailureKind.RateLimited,
            _ when (int)status >= FirstServerErrorStatus => CheckoutComFailureKind.ServerError,
            _ => CheckoutComFailureKind.Refused,
        };
    }

    /// <summary>Reads a success body into a wire record.</summary>
    /// <typeparam name="T">The wire record.</typeparam>
    /// <param name="text">The response body text.</param>
    /// <param name="operation">What was being done, for the error message.</param>
    /// <returns>The record.</returns>
    /// <exception cref="CheckoutComApiException">The body is not the JSON the call promises.</exception>
    private static T Read<T>(string text, string operation)
        where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(text)
                ?? throw new CheckoutComApiException(operation, CheckoutComFailureKind.Unreadable);
        }
        catch (JsonException)
        {
            // The parser's message can quote the body, so the cause is dropped.
            throw new CheckoutComApiException(operation, CheckoutComFailureKind.Unreadable);
        }
    }
}
