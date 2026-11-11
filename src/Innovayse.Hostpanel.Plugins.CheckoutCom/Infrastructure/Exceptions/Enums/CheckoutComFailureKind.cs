namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Exceptions.Enums;

/// <summary>
/// How a call to Checkout.com failed. The gateway decides by the kind, never by the text of a message. Values start at
/// 1; 0 is not a kind.
/// </summary>
internal enum CheckoutComFailureKind
{
    /// <summary>The call took longer than the plugin waits for it.</summary>
    Timeout = 1,

    /// <summary>The connection broke or could not be made.</summary>
    Transport = 2,

    /// <summary>
    /// Checkout.com answered with a success status and a body that is not the JSON the call promises.
    /// </summary>
    Unreadable = 3,

    /// <summary>Checkout.com answered 404: it does not know what was asked for.</summary>
    NotFound = 4,

    /// <summary>Checkout.com refused the call with any other failure status.</summary>
    Refused = 5,
}
