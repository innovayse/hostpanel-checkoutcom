using System.Net;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Exceptions.Enums;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Exceptions;

/// <summary>
/// A call to Checkout.com failed: Checkout.com refused it, answered with something unreadable, oversized or from
/// another address, or did not answer. The message names the operation, the kind of failure, the HTTP status and a
/// short error type, and nothing else: no response detail, no credential and no payer data. It carries no inner
/// exception either, because the text of a network exception can name an address or part of the request, and a host or
/// a logger writes the inner exception when it prints the whole exception.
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
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="kind"/> is not a defined kind.</exception>
    internal CheckoutComApiException(
        string operation,
        CheckoutComFailureKind kind,
        HttpStatusCode? status = null,
        string? errorType = null)
        : base(BuildMessage(operation, kind, status, errorType))
    {
        Kind = kind;
        Status = status;
        ErrorType = errorType;
    }

    /// <summary>Gets how the call failed.</summary>
    internal CheckoutComFailureKind Kind { get; }

    /// <summary>Gets the HTTP status, or <see langword="null"/> when there was none.</summary>
    internal HttpStatusCode? Status { get; }

    /// <summary>Gets Checkout.com's bounded error type, or <see langword="null"/>.</summary>
    internal string? ErrorType { get; }

    /// <summary>Builds the message from the parts that are safe to show.</summary>
    /// <param name="operation">What was being done.</param>
    /// <param name="kind">How the call failed.</param>
    /// <param name="status">The HTTP status, or <see langword="null"/>.</param>
    /// <param name="errorType">Checkout.com's bounded error type, or <see langword="null"/>.</param>
    /// <returns>The message.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="kind"/> is not a defined kind.</exception>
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
            CheckoutComFailureKind.TooLarge => "the answer was too large",
            CheckoutComFailureKind.RedirectedAway => "the answer came from another address",
            CheckoutComFailureKind.NotFound => HttpText(status),
            CheckoutComFailureKind.Refused => HttpText(status),
            CheckoutComFailureKind.RateLimited => HttpText(status),
            CheckoutComFailureKind.ServerError => HttpText(status),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown Checkout.com failure kind."),
        };
        var name = string.IsNullOrEmpty(errorType) ? string.Empty : $" {errorType}";
        return $"Checkout.com {operation} failed: {shown}{name}.";
    }

    /// <summary>Words the status of an answer that failed with one.</summary>
    /// <param name="status">The HTTP status, or <see langword="null"/>.</param>
    /// <returns>The status as <c>HTTP 422</c>, or a sentence when there was none.</returns>
    private static string HttpText(HttpStatusCode? status)
    {
        return status is { } code ? $"HTTP {(int)code}" : "no usable response";
    }
}
