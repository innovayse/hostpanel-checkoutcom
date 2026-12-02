using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Application.Interfaces;

/// <summary>
/// Reads the body of a Checkout.com webhook delivery. The application layer depends on this port, never on the wire
/// format.
/// </summary>
internal interface ICheckoutComWebhookReader
{
    /// <summary>Reads the event of a delivery.</summary>
    /// <param name="body">The raw request body.</param>
    /// <returns>The event, or <see langword="null"/> when the body is not an event.</returns>
    CheckoutComWebhookEvent? Read(ReadOnlySpan<byte> body);
}
