using System.Text.Json;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Dtos;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure;

/// <summary>Reads the JSON body of a Checkout.com webhook delivery into the plugin's own event.</summary>
internal sealed class CheckoutComWebhookReader : ICheckoutComWebhookReader
{
    /// <summary>The options a body is read with; the wire records name every member.</summary>
    private static readonly JsonSerializerOptions JsonOptions = new();

    /// <inheritdoc/>
    public CheckoutComWebhookEvent? Read(ReadOnlySpan<byte> body)
    {
        try
        {
            return JsonSerializer.Deserialize<CheckoutComWebhookWire>(body, JsonOptions)?.ToDomain();
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
