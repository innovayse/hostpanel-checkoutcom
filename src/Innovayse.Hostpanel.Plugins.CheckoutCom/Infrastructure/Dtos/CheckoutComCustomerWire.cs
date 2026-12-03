using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Dtos;

/// <summary>
/// The customer details of a request: either the id of a stored customer, or the e-mail address of a payer who is not
/// one. Checkout.com takes one of the two, so a member that is not set is left out.
/// </summary>
/// <param name="Email">The e-mail address of the payer, or <see langword="null"/> to leave it out.</param>
/// <param name="Id">The id of a stored customer, or <see langword="null"/> to leave it out.</param>
internal sealed record CheckoutComCustomerWire(
    [property: JsonPropertyName("email")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? Email,
    [property: JsonPropertyName("id")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? Id = null);
