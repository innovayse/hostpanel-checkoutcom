using System.Net;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Exceptions;

/// <summary>
/// A call to Checkout.com failed: Checkout.com refused it, answered with something unreadable, or did not answer. The message
/// names the operation, the HTTP status and Checkout.com's error type, and nothing else: no response detail, no credential
/// and no payer data.
/// </summary>
public sealed class CheckoutComApiException : Exception
{
    /// <summary>Initializes the exception.</summary>
    /// <param name="operation">What was being done, for example <c>create payment page</c>.</param>
    /// <param name="status">The HTTP status, or <see langword="null"/> for a failure that produced none (a timeout, a broken connection or an unreadable answer).</param>
    /// <param name="errorType">Checkout.com's error type, for example <c>request_invalid</c>, or <see langword="null"/> when it gave none.</param>
    /// <param name="innerException">The exception that caused the failure, if any.</param>
    public CheckoutComApiException(string operation, HttpStatusCode? status, string? errorType, Exception? innerException = null)
        : base(BuildMessage(operation, status, errorType), innerException)
    {
        Status = status;
        ErrorType = errorType;
    }

    /// <summary>Gets the HTTP status, or <see langword="null"/> when there was none.</summary>
    public HttpStatusCode? Status { get; }

    /// <summary>Gets Checkout.com's error type, or <see langword="null"/>.</summary>
    public string? ErrorType { get; }

    /// <summary>Builds the message from the parts that are safe to show.</summary>
    /// <param name="operation">What was being done.</param>
    /// <param name="status">The HTTP status, or <see langword="null"/>.</param>
    /// <param name="errorType">Checkout.com's error type, or <see langword="null"/>.</param>
    /// <returns>The message.</returns>
    private static string BuildMessage(string operation, HttpStatusCode? status, string? errorType)
    {
        var shown = status is { } code ? $"HTTP {(int)code}" : "no usable response";
        var name = string.IsNullOrEmpty(errorType) ? string.Empty : $" {errorType}";
        return $"Checkout.com {operation} failed: {shown}{name}.";
    }
}
