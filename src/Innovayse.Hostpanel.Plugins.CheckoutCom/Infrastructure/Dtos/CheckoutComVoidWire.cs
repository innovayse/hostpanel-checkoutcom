using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Dtos;

/// <summary>The answer to a void request.</summary>
/// <param name="ActionId">The id of the void action.</param>
internal sealed record CheckoutComVoidWire([property: JsonPropertyName("action_id")] string? ActionId)
{
    /// <summary>Converts the wire void into the plugin's own void.</summary>
    /// <returns>The void.</returns>
    public CheckoutComVoid ToDomain()
    {
        return new CheckoutComVoid(ActionId);
    }
}
