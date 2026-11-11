using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Dtos;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Exceptions;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure;

/// <summary>
/// Low-level HTTP client for the Checkout.com calls this plugin uses: hosted payments pages, payment details, the actions
/// list and refunds. It turns every failure into a <see cref="CheckoutComApiException"/> and never logs or reports the secret
/// key or a response body.
/// </summary>
internal sealed class CheckoutComApiClient : ICheckoutComApi
{
    /// <summary>The scheme the secret key is sent under.</summary>
    private const string BearerScheme = "Bearer";

    /// <summary>The header that makes a repeated refund a no-op at Checkout.com.</summary>
    private const string IdempotencyHeader = "Cko-Idempotency-Key";

    /// <summary>The media type of every request and answer.</summary>
    private const string JsonMediaType = "application/json";

    /// <summary>The longest one call to Checkout.com may take before it counts as a transport failure.</summary>
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);

    /// <summary>How the JSON answers of Checkout.com are read: property names are given on the wire records.</summary>
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    /// <summary>HTTP client used for every call to Checkout.com.</summary>
    private readonly HttpClient _http;

    /// <summary>The API host of the environment the key belongs to.</summary>
    private readonly Uri _baseAddress;

    /// <summary>The secret key every call is authorised with; never written to a log or an exception message.</summary>
    private readonly string _secretKey;

    /// <summary>Structured logger; the key and bodies are never logged.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes the client.</summary>
    /// <param name="http">HTTP client used for every call.</param>
    /// <param name="baseAddress">The API host of the environment, from <see cref="CheckoutComHosts.ApiBaseAddress"/>.</param>
    /// <param name="secretKey">The Checkout.com secret key, sandbox or production.</param>
    /// <param name="logger">Structured logger.</param>
    public CheckoutComApiClient(HttpClient http, Uri baseAddress, string secretKey, ILogger logger)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(secretKey);

        _http = http;
        _baseAddress = baseAddress;
        _secretKey = secretKey;
        _logger = logger;
    }

    /// <inheritdoc/>
    /// <exception cref="CheckoutComApiException">Checkout.com refused the call or could not be reached.</exception>
    public async Task<CheckoutComPaymentPage> CreatePaymentPageAsync(
        PaymentInstruction instruction, CheckoutComCurrency currency, CheckoutComPageSettings settings, CancellationToken ct)
    {
        var body = CheckoutComRequests.CreatePaymentPage(instruction, currency, settings);
        var text = await SendAsync(HttpMethod.Post, CheckoutComEndpoints.HostedPayments, CheckoutComOperations.CreatePaymentPage, body, null, ct);
        return Read<CheckoutComPaymentPageWire>(text, CheckoutComOperations.CreatePaymentPage).ToDomain();
    }

    /// <inheritdoc/>
    /// <exception cref="CheckoutComApiException">Checkout.com refused the call or could not be reached.</exception>
    public async Task<CheckoutComPaymentPage> GetPaymentPageAsync(string pageId, CancellationToken ct)
    {
        var text = await SendAsync(HttpMethod.Get, CheckoutComEndpoints.HostedPayment(pageId), CheckoutComOperations.GetPaymentPage, null, null, ct);
        return Read<CheckoutComPaymentPageWire>(text, CheckoutComOperations.GetPaymentPage).ToDomain();
    }

    /// <inheritdoc/>
    /// <exception cref="CheckoutComApiException">Checkout.com refused the call or could not be reached.</exception>
    public async Task<CheckoutComPayment> GetPaymentAsync(string paymentId, CancellationToken ct)
    {
        var text = await SendAsync(HttpMethod.Get, CheckoutComEndpoints.Payment(paymentId), CheckoutComOperations.GetPayment, null, null, ct);
        return Read<CheckoutComPaymentWire>(text, CheckoutComOperations.GetPayment).ToDomain();
    }

    /// <inheritdoc/>
    /// <exception cref="CheckoutComApiException">Checkout.com refused the call or could not be reached.</exception>
    public async Task<IReadOnlyList<CheckoutComAction>> ListActionsAsync(string paymentId, CancellationToken ct)
    {
        var text = await SendAsync(HttpMethod.Get, CheckoutComEndpoints.Actions(paymentId), CheckoutComOperations.ListActions, null, null, ct);
        return Read<List<CheckoutComActionWire>>(text, CheckoutComOperations.ListActions).Select(action => action.ToDomain()).ToList();
    }

    /// <inheritdoc/>
    /// <exception cref="CheckoutComApiException">Checkout.com refused the call or could not be reached.</exception>
    public async Task<CheckoutComRefund> CreateRefundAsync(string paymentId, long amountMinor, string requestId, CancellationToken ct)
    {
        var body = CheckoutComRequests.Refund(amountMinor, requestId);
        var text = await SendAsync(HttpMethod.Post, CheckoutComEndpoints.Refunds(paymentId), CheckoutComOperations.CreateRefund, body, requestId, ct);
        return Read<CheckoutComRefundWire>(text, CheckoutComOperations.CreateRefund).ToDomain();
    }

    /// <summary>Sends an authorised call and returns the body of a success answer.</summary>
    /// <param name="method">The HTTP method.</param>
    /// <param name="path">The path below the API host.</param>
    /// <param name="operation">What is being done, for the error message.</param>
    /// <param name="jsonBody">The JSON body, or <see langword="null"/> for none.</param>
    /// <param name="idempotencyKey">The <c>Cko-Idempotency-Key</c>, or <see langword="null"/> for none.</param>
    /// <param name="ct">Cancellation token of the caller; a cancellation the caller asked for stays a cancellation.</param>
    /// <returns>The response body text.</returns>
    /// <exception cref="CheckoutComApiException">Checkout.com answered with a failure status, or could not be reached in time.</exception>
    private async Task<string> SendAsync(
        HttpMethod method, string path, string operation, string? jsonBody, string? idempotencyKey, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, new Uri(_baseAddress, path));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(JsonMediaType));
        request.Headers.Authorization = new AuthenticationHeaderValue(BearerScheme, _secretKey);
        if (idempotencyKey is not null)
        {
            request.Headers.TryAddWithoutValidation(IdempotencyHeader, idempotencyKey);
        }

        if (jsonBody is not null)
        {
            request.Content = new StringContent(jsonBody, Encoding.UTF8, JsonMediaType);
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(RequestTimeout);
        try
        {
            using var response = await _http.SendAsync(request, timeout.Token);
            var text = await response.Content.ReadAsStringAsync(timeout.Token);
            if (response.IsSuccessStatusCode)
            {
                return text;
            }

            throw Failure(operation, response.StatusCode, text);
        }
        catch (OperationCanceledException ex) when (!ct.IsCancellationRequested)
        {
            // Only the timeout fired: the caller did not cancel.
            _logger.LogWarning("Checkout.com {Operation} timed out", operation);
            throw new CheckoutComApiException(operation, null, null, ex);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning("Checkout.com {Operation} could not reach Checkout.com: {Reason}", operation, ex.GetType().Name);
            throw new CheckoutComApiException(operation, null, null, ex);
        }
    }

    /// <summary>Builds the exception for a failure answer, taking only the error type from the body.</summary>
    /// <param name="operation">What was being done.</param>
    /// <param name="status">The HTTP status.</param>
    /// <param name="text">The response body text; read for the error type and discarded.</param>
    /// <returns>The exception.</returns>
    private CheckoutComApiException Failure(string operation, HttpStatusCode status, string text)
    {
        string? errorType = null;
        try
        {
            errorType = JsonSerializer.Deserialize<CheckoutComErrorWire>(text, JsonOptions)?.ErrorType;
        }
        catch (JsonException)
        {
            // An HTML or empty error page: the status alone is reported.
        }

        _logger.LogWarning("Checkout.com {Operation} answered HTTP {Status} {ErrorType}", operation, (int)status, errorType);
        return new CheckoutComApiException(operation, status, errorType);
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
            return JsonSerializer.Deserialize<T>(text, JsonOptions)
                ?? throw new CheckoutComApiException(operation, null, null);
        }
        catch (JsonException ex)
        {
            throw new CheckoutComApiException(operation, null, null, ex);
        }
    }
}
