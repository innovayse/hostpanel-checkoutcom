using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Dtos;

/// <summary>The body that creates a customer.</summary>
/// <param name="Email">The e-mail address of the customer.</param>
/// <param name="Name">The name of the customer, or <see langword="null"/> to leave it out.</param>
/// <param name="Metadata">The metadata that ties the customer to the host's client.</param>
internal sealed record CheckoutComCreateCustomerRequestWire(
    [property: JsonPropertyName("email")] string Email,
    [property: JsonPropertyName("name")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? Name,
    [property: JsonPropertyName("metadata")] CheckoutComClientMetadataWire Metadata)
{
    /// <summary>The name of the metadata member that holds the host's reference of the client.</summary>
    public const string ClientReferenceName = "clientReference";
}
