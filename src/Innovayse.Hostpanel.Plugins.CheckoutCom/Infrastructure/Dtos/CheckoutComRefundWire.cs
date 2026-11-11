using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Dtos;

/// <summary>The answer to a refund request.</summary>
/// <param name="ActionId">The id of the refund action.</param>
internal sealed record CheckoutComRefundWire([property: JsonPropertyName("action_id")] string? ActionId)
{
    /// <summary>Converts the wire refund into the plugin's own refund.</summary>
    /// <returns>The refund.</returns>
    public CheckoutComRefund ToDomain()
    {
        return new CheckoutComRefund(ActionId);
    }
}
