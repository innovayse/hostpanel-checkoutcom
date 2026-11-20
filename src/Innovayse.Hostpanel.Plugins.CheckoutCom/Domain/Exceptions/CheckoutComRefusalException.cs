using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Domain.Exceptions;

/// <summary>
/// The plugin refused to act, because an answer cannot be trusted or an action cannot be told safe. The message is a
/// fixed sentence that names no secret, no response body and no payer data.
/// </summary>
public sealed class CheckoutComRefusalException : Exception
{
    /// <summary>Initializes the exception.</summary>
    /// <param name="kind">Why the plugin refused.</param>
    /// <param name="message">A fixed sentence that is safe to show.</param>
    internal CheckoutComRefusalException(CheckoutComRefusalKind kind, string message)
        : base(message)
    {
        Kind = kind;
    }

    /// <summary>Gets why the plugin refused.</summary>
    internal CheckoutComRefusalKind Kind { get; }
}
