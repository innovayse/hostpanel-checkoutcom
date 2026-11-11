using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;

/// <summary>Knows the two environments by name and which one is the other, in one place.</summary>
internal static class CheckoutComModes
{
    /// <summary>The <c>mode</c> setting value that selects the sandbox.</summary>
    public const string SandboxName = "sandbox";

    /// <summary>The <c>mode</c> setting value that selects the production environment.</summary>
    public const string ProductionName = "production";

    /// <summary>Gets the name of a mode as the <c>mode</c> setting writes it.</summary>
    /// <param name="mode">The mode.</param>
    /// <returns>The name.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="mode"/> is not a defined mode.</exception>
    public static string Name(CheckoutComMode mode)
    {
        return mode switch
        {
            CheckoutComMode.Sandbox => SandboxName,
            CheckoutComMode.Production => ProductionName,
            _ => throw Undefined(mode),
        };
    }

    /// <summary>Gets the other environment than the given one.</summary>
    /// <param name="mode">The mode.</param>
    /// <returns>Production for the sandbox, the sandbox for production.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="mode"/> is not a defined mode.</exception>
    public static CheckoutComMode Other(CheckoutComMode mode)
    {
        return mode switch
        {
            CheckoutComMode.Sandbox => CheckoutComMode.Production,
            CheckoutComMode.Production => CheckoutComMode.Sandbox,
            _ => throw Undefined(mode),
        };
    }

    /// <summary>Builds the error every switch on a mode throws for a value that is not a defined mode.</summary>
    /// <param name="mode">The value.</param>
    /// <returns>The exception to throw.</returns>
    public static ArgumentOutOfRangeException Undefined(CheckoutComMode mode)
    {
        return new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown Checkout.com mode.");
    }
}
