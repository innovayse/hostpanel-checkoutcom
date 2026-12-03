using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Dtos;

/// <summary>A Checkout.com webhook event, as delivered.</summary>
/// <param name="Type">The event type, for example <c>payment_approved</c>.</param>
/// <param name="Data">The data of the event.</param>
internal sealed record CheckoutComWebhookWire(
    [property: JsonPropertyName("type")] string? Type,
    [property: JsonPropertyName("data")] CheckoutComWebhookDataWire? Data)
{
    /// <summary>Converts the wire event into the plugin's own event.</summary>
    /// <returns>The event.</returns>
    public CheckoutComWebhookEvent ToDomain()
    {
        return new CheckoutComWebhookEvent(Type, Data?.Reference, Data?.PaymentReference);
    }
}
