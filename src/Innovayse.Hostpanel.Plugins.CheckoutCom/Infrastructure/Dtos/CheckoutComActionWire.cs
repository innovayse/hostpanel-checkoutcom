using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Dtos;

/// <summary>One action of a payment as the actions list returns it.</summary>
/// <param name="Id">The action id.</param>
/// <param name="Type">The action type word, for example <c>Refund</c>.</param>
/// <param name="Reference">The reference the action was made under.</param>
/// <param name="Approved">Whether the action was approved; absent is taken as no.</param>
internal sealed record CheckoutComActionWire(
    [property: JsonPropertyName("id")] string? Id,
    [property: JsonPropertyName("type")] string? Type = null,
    [property: JsonPropertyName("reference")] string? Reference = null,
    [property: JsonPropertyName("approved")] bool? Approved = null)
{
    /// <summary>Converts the wire action into the plugin's own action.</summary>
    /// <returns>The action.</returns>
    public CheckoutComAction ToDomain()
    {
        return new CheckoutComAction(Id, Type, Reference, Approved ?? false);
    }
}
