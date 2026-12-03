namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;

/// <summary>A customer Checkout.com keeps, with the cards stored for it.</summary>
/// <param name="Id">The customer id (<c>cus_</c> followed by letters and digits).</param>
/// <param name="Instruments">The cards stored for the customer; empty when there are none.</param>
/// <param name="DefaultInstrumentId">The id of the customer's default card, or <see langword="null"/> when none is set.</param>
/// <param name="ClientReference">
/// The host's reference of the client the plugin made the customer for, or <see langword="null"/> when the customer was
/// made by someone else.
/// </param>
internal sealed record CheckoutComCustomer(
    string? Id,
    IReadOnlyList<CheckoutComInstrument> Instruments,
    string? DefaultInstrumentId,
    string? ClientReference = null)
{
    /// <summary>
    /// Tells whether this answer is for the customer that was asked about, so an answer for another customer never
    /// lists, changes or removes the cards of the one asked for.
    /// </summary>
    /// <param name="requestedId">The customer id that was asked about.</param>
    /// <returns><see langword="true"/> when the answer carries exactly that id.</returns>
    public bool IsFor(string requestedId)
    {
        return string.Equals(Id, requestedId, StringComparison.Ordinal);
    }

    /// <summary>Finds a stored card by id.</summary>
    /// <param name="instrumentId">The instrument id.</param>
    /// <returns>The card, or <see langword="null"/> when it is not stored for this customer.</returns>
    public CheckoutComInstrument? Find(string instrumentId)
    {
        return Instruments.FirstOrDefault(i => string.Equals(i.Id, instrumentId, StringComparison.Ordinal));
    }
}
