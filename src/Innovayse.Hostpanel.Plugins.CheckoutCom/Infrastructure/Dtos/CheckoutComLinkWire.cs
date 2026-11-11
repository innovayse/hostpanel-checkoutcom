using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Dtos;

/// <summary>One link of a Checkout.com resource.</summary>
/// <param name="Href">The address the link points to.</param>
internal sealed record CheckoutComLinkWire([property: JsonPropertyName("href")] string? Href);
