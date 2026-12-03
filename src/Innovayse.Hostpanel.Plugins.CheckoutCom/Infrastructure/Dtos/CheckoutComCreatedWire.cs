using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Dtos;

/// <summary>The answer to a create call that names only the id of what it made (a customer).</summary>
/// <param name="Id">The id of the created resource.</param>
internal sealed record CheckoutComCreatedWire([property: JsonPropertyName("id")] string? Id);
