using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Dtos;

/// <summary>The <c>card</c> member of <see cref="CheckoutComStoreCardWire"/>.</summary>
/// <param name="StorePaymentDetails">The <c>store_payment_details</c> value: <c>enabled</c>.</param>
internal sealed record CheckoutComStoreCardCardWire(
    [property: JsonPropertyName("store_payment_details")] string StorePaymentDetails);
