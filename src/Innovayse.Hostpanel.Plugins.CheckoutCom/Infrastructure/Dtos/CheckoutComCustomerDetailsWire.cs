using System.Text.Json;
using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Dtos;

/// <summary>A customer as the Customers API returns it, with the instruments stored for it.</summary>
/// <param name="Id">The customer id.</param>
/// <param name="Default">The id of the default instrument.</param>
/// <param name="Instruments">The instruments stored for the customer.</param>
/// <param name="Metadata">The metadata the customer was made with.</param>
internal sealed record CheckoutComCustomerDetailsWire(
    [property: JsonPropertyName("id")] string? Id,
    [property: JsonPropertyName("default")] string? Default = null,
    [property: JsonPropertyName("instruments")] List<CheckoutComCardWire?>? Instruments = null,
    [property: JsonPropertyName("metadata")] JsonElement? Metadata = null)
{
    /// <summary>Converts the wire customer into the plugin's own customer; an instrument that is no card is dropped.</summary>
    /// <returns>The customer.</returns>
    public CheckoutComCustomer ToDomain()
    {
        var cards = (Instruments ?? [])
            .OfType<CheckoutComCardWire>()
            .Select(card => card.ToDomain())
            .OfType<CheckoutComInstrument>()
            .ToList();
        return new CheckoutComCustomer(Id, cards, Default, ReadClientReference());
    }

    /// <summary>Reads the client reference out of the metadata.</summary>
    /// <returns>The reference, or <see langword="null"/> when the metadata holds no text under its name.</returns>
    private string? ReadClientReference()
    {
        if (Metadata is not { ValueKind: JsonValueKind.Object } metadata
            || !metadata.TryGetProperty(CheckoutComCreateCustomerRequestWire.ClientReferenceName, out var value)
            || value.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        return value.GetString();
    }
}
