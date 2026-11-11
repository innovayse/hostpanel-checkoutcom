namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Exceptions.Enums;

/// <summary>
/// How a call to Checkout.com failed. The gateway decides by the kind, never by the text of a message. Values start at
/// 1, are written out, and a number is never reused for another kind; 0 is not a kind.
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

    /// <summary>Checkout.com refused the call with a failure status that has no kind of its own.</summary>
    Refused = 5,

    /// <summary>Checkout.com answered 429: too many calls, so the same call may work later.</summary>
    RateLimited = 6,

    /// <summary>Checkout.com answered 5xx: it failed on its own side, so the same call may work later.</summary>
    ServerError = 7,

    /// <summary>The answer is longer than the client reads, whatever its status.</summary>
    TooLarge = 8,

    /// <summary>The answer came from another address than the one that was called, as after a redirect.</summary>
    RedirectedAway = 9,
}
