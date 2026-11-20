namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Domain.Enums;

/// <summary>
/// The type of an action on a payment (<c>Authorization</c>, <c>Capture</c>, <c>Refund</c> and so on). Read with
/// <see cref="CheckoutComStatusWords.Parse{TEnum}"/>. Only the refund and the void are named, because they are the
/// only actions the plugin looks for. Values start at 1.
/// </summary>
internal enum CheckoutComActionType
{
    /// <summary>An action type this plugin does not look for.</summary>
    Unknown = 1,

    /// <summary>Money was sent back to the payer.</summary>
    Refund = 2,

    /// <summary>An authorization was voided before it was captured.</summary>
    Void = 3,
}
