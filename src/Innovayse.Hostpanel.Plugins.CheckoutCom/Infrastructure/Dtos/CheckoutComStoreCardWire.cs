using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Infrastructure.Dtos;

/// <summary>
/// The <c>payment_method_configuration</c> member of a page request that asks Checkout.com to store the payer's card.
/// The consent of the payer is recorded by the host before the page is created, so the card is stored without asking
/// again on the page.
/// </summary>
/// <param name="Card">The card settings.</param>
internal sealed record CheckoutComStoreCardWire([property: JsonPropertyName("card")] CheckoutComStoreCardCardWire Card)
{
    /// <summary>Builds the member for a payer whose consent the host holds.</summary>
    /// <returns>The member.</returns>
    public static CheckoutComStoreCardWire Enabled()
    {
        return new CheckoutComStoreCardWire(new CheckoutComStoreCardCardWire(StoreEnabled));
    }

    /// <summary>The value that stores the card because the consent was collected already.</summary>
    private const string StoreEnabled = "enabled";
}
