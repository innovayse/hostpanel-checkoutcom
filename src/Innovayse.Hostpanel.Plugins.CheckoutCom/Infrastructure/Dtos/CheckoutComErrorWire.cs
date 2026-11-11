using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Dtos;

/// <summary>
/// The error body of a failed call. Checkout.com also writes a request id and a list of error codes; they are deliberately
/// not read, because they can repeat what was sent.
/// </summary>
/// <param name="ErrorType">The short error type, for example <c>request_invalid</c>.</param>
internal sealed record CheckoutComErrorWire([property: JsonPropertyName("error_type")] string? ErrorType);
