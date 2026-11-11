namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Domain.Enums;

/// <summary>
/// Which Checkout.com environment the plugin talks to, the <c>mode</c> setting. The two environments have separate hosts and
/// separate secret keys, and a key never works in the other one. Values start at 1; 0 is not a mode.
/// </summary>
internal enum CheckoutComMode
{
    /// <summary>The sandbox: payments are simulated and no real money moves.</summary>
    Sandbox = 1,

    /// <summary>The production environment: payments are real and money moves.</summary>
    Production = 2,
}
