using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Dtos;

/// <summary>
/// The error body of a failed call. Checkout.com also writes a request id and a list of error codes; they are
/// deliberately not read, because they can repeat what was sent.
/// </summary>
/// <param name="ErrorType">The short error type, for example <c>request_invalid</c>.</param>
internal sealed record CheckoutComErrorWire([property: JsonPropertyName("error_type")] string? ErrorType)
{
    /// <summary>The longest error type that is reported.</summary>
    private const int MaxErrorTypeLength = 64;

    /// <summary>The separator that error types use between words.</summary>
    private const char Underscore = '_';

    /// <summary>
    /// Gets the error type only when it is a short word of lower case letters, digits and underscores, which is what
    /// Checkout.com sends; anything longer or stranger could repeat what was sent and never enters a message or a log.
    /// </summary>
    /// <returns>The error type, or <see langword="null"/> when it is missing or not of that shape.</returns>
    public string? Bounded()
    {
        var shaped = ErrorType is { Length: > 0 and <= MaxErrorTypeLength } type
            && type.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == Underscore);
        return shaped ? ErrorType : null;
    }
}
