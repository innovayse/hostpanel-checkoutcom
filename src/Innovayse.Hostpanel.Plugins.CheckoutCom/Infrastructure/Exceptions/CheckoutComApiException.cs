using System.Net;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Exceptions.Enums;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Exceptions;

/// <summary>
/// A call to Checkout.com failed: Checkout.com refused it, answered with something unreadable, or did not answer. The
/// message names the operation, the kind of failure, the HTTP status and a short error type, and nothing else: no
/// response detail, no credential and no payer data.
/// </summary>
public sealed class CheckoutComApiException : Exception
{
    /// <summary>Initializes the exception.</summary>
    /// <param name="operation">What was being done, for example <c>create payment page</c>.</param>
    /// <param name="kind">How the call failed.</param>
    /// <param name="status">The HTTP status, or <see langword="null"/> for a failure that produced none.</param>
    /// <param name="errorType">
    /// Checkout.com's error type, already bounded, for example <c>request_invalid</c>, or <see langword="null"/>.
    /// </param>
    /// <param name="innerException">The exception that caused the failure, if any.</param>
    internal CheckoutComApiException(
        string operation,
        CheckoutComFailureKind kind,
        HttpStatusCode? status = null,
        string? errorType = null,
        Exception? innerException = null)
        : base(BuildMessage(operation, kind, status, errorType), innerException)
    {
        Kind = kind;
        Status = status;
        ErrorType = errorType;
    }

    /// <summary>Gets how the call failed.</summary>
    internal CheckoutComFailureKind Kind { get; }

    /// <summary>Gets the HTTP status, or <see langword="null"/> when there was none.</summary>
    public HttpStatusCode? Status { get; }

    /// <summary>Gets Checkout.com's bounded error type, or <see langword="null"/>.</summary>
    public string? ErrorType { get; }

    /// <summary>Builds the message from the parts that are safe to show.</summary>
    /// <param name="operation">What was being done.</param>
    /// <param name="kind">How the call failed.</param>
    /// <param name="status">The HTTP status, or <see langword="null"/>.</param>
    /// <param name="errorType">Checkout.com's bounded error type, or <see langword="null"/>.</param>
    /// <returns>The message.</returns>
    private static string BuildMessage(
        string operation,
        CheckoutComFailureKind kind,
        HttpStatusCode? status,
        string? errorType)
    {
        var shown = kind switch
        {
            CheckoutComFailureKind.Timeout => "timed out",
            CheckoutComFailureKind.Transport => "could not be reached",
            CheckoutComFailureKind.Unreadable => "the answer was not readable",
            _ => status is { } code ? $"HTTP {(int)code}" : "no usable response",
        };
        var name = string.IsNullOrEmpty(errorType) ? string.Empty : $" {errorType}";
        return $"Checkout.com {operation} failed: {shown}{name}.";
    }
}
