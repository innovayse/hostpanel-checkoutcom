using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Dtos;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Exceptions.Enums;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure;

/// <summary>
/// Low-level HTTP client for the Checkout.com calls this plugin uses: hosted payments pages, payment details, the
/// actions list and refunds. It turns every failure into a <see cref="CheckoutComApiException"/> and never logs or
/// reports the secret key or a response body. An answer is read only up to <see cref="MaxResponseBytes"/>, and only
/// when it comes from the host that was called.
/// </summary>
internal sealed class CheckoutComApiClient : ICheckoutComApi
{
    /// <summary>
    /// The most bytes of an answer the client reads, for a success and for a failure alike; the answers it expects are
    /// a few kilobytes at most.
    /// </summary>
    public const int MaxResponseBytes = 1024 * 1024;

    /// <summary>How many bytes of an answer are read in one step.</summary>
    private const int ReadChunkBytes = 8192;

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

    /// <summary>The longest one call may take before it counts as a timeout.</summary>
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);

    /// <summary>HTTP client used for every call to Checkout.com.</summary>
    private readonly HttpClient _http;

    /// <summary>The API host of the environment the key belongs to.</summary>
    private readonly Uri _baseAddress;

    /// <summary>The secret key every call is authorised with; never written to a log or an exception message.</summary>
    private readonly string _secretKey;

    /// <summary>Structured logger; the key and bodies are never logged.</summary>
    private readonly ILogger _logger;

    /// <summary>The clock the timeout of a call runs on.</summary>
    private readonly TimeProvider _time;

    /// <summary>Initializes the client.</summary>
    /// <param name="http">HTTP client used for every call.</param>
    /// <param name="baseAddress">
    /// The API host of the environment, from <see cref="CheckoutComHosts.ApiBaseAddress"/>.
    /// </param>
    /// <param name="secretKey">The Checkout.com secret key, sandbox or production.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="time">The clock the timeout of a call runs on.</param>
    public CheckoutComApiClient(HttpClient http, Uri baseAddress, string secretKey, ILogger logger, TimeProvider time)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(secretKey);

        _http = http;
        _baseAddress = baseAddress;
        _secretKey = secretKey;
        _logger = logger;
        _time = time;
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

        using var timeout = new CancellationTokenSource(RequestTimeout, _time);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, timeout.Token);
        try
        {
            // The headers only: with the default the client reads the whole body into memory before it returns, which
            // would make the limit on the body below no limit at all.
            using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, linked.Token);
            RequireCalledHost(response, address, operation);
            var text = await ReadBoundedAsync(response.Content, operation, response.StatusCode, linked.Token);
            if (response.IsSuccessStatusCode)
            {
                return text;
            }

            throw Failure(operation, response.StatusCode, text);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            // Only the timeout fired: the caller did not cancel. The cause is dropped: it names nothing the message
            // needs, and a network exception can carry parts of the request.
            _logger.LogWarning("Checkout.com {Operation} timed out", operation);
            throw new CheckoutComApiException(operation, CheckoutComFailureKind.Timeout);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException)
        {
            // An IOException is a body that broke after the headers had arrived; like a connection that never opened,
            // it names nothing the message needs, so only the type of the exception is kept.
            _logger.LogWarning("Checkout.com {Operation} could not be reached: {Reason}", operation, ex.GetType().Name);
            throw new CheckoutComApiException(operation, CheckoutComFailureKind.Transport);
        }
    }

    /// <summary>
    /// Reads at most <see cref="MaxResponseBytes"/> of an answer body as text. The answer arrives with its headers read
    /// only (see <see cref="SendAsync"/>), so the body is still on the wire when this starts: a body that announces
    /// more than the limit is refused without a byte of it being read, and one that does not announce its length is
    /// read in steps and abandoned as soon as it passes the limit.
    /// </summary>
    /// <param name="content">The body.</param>
    /// <param name="operation">What is being done, for the error.</param>
    /// <param name="status">The HTTP status of the answer, for the error.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The body text.</returns>
    /// <exception cref="CheckoutComApiException">The body is longer than <see cref="MaxResponseBytes"/>.</exception>
    private static async Task<string> ReadBoundedAsync(
        HttpContent content,
        string operation,
        HttpStatusCode status,
        CancellationToken ct)
    {
        if (content.Headers.ContentLength > MaxResponseBytes)
        {
            throw new CheckoutComApiException(operation, CheckoutComFailureKind.TooLarge, status);
        }

        await using var stream = await content.ReadAsStreamAsync(ct);
        using var buffer = new MemoryStream();
        var chunk = new byte[ReadChunkBytes];
        int read;
        while ((read = await stream.ReadAsync(chunk.AsMemory(), ct)) > 0)
        {
            if (buffer.Length + read > MaxResponseBytes)
            {
                throw new CheckoutComApiException(operation, CheckoutComFailureKind.TooLarge, status);
            }

            buffer.Write(chunk, 0, read);
        }

        return Encoding.UTF8.GetString(buffer.ToArray());
    }

    /// <summary>
    /// Refuses an answer that did not come from the host that was called. The HTTP client of the host follows redirects
    /// on its own, and this plugin cannot switch that off, so a redirect to another host cannot be stopped before the
    /// request is repeated there. What this check guarantees is that such an answer is never read and never believed.
    /// An answer that does not report the address it came from is refused too: the client of the host always fills it
    /// in, so a missing one is not an answer this plugin can vouch for.
    /// </summary>
    /// <param name="response">The answer.</param>
    /// <param name="called">The address that was called.</param>
    /// <param name="operation">What is being done, for the error.</param>
    /// <exception cref="CheckoutComApiException">
    /// The final address of the answer is missing, is not https, or is on another host.
    /// </exception>
    private void RequireCalledHost(HttpResponseMessage response, Uri called, string operation)
    {
        var final = response.RequestMessage?.RequestUri;
        if (final is null
            || final.Scheme != Uri.UriSchemeHttps
            || !string.Equals(final.Host, called.Host, StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogWarning("Checkout.com {Operation} was answered from a host that was not called", operation);
            throw new CheckoutComApiException(operation, CheckoutComFailureKind.RedirectedAway, response.StatusCode);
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
