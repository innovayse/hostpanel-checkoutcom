namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;

/// <summary>Tells which dispute statuses mean the money of a payment is gone for good.</summary>
internal static class CheckoutComDisputeStates
{
    /// <summary>The dispute was decided against the merchant.</summary>
    private const string Lost = "lost";

    /// <summary>The merchant gave up the dispute and accepted the charge-back.</summary>
    private const string Accepted = "accepted";

    /// <summary>The arbitration was decided against the merchant.</summary>
    private const string ArbitrationLost = "arbitration_lost";

    /// <summary>
    /// Tells whether a dispute status means the charge-back stands. Every other status, including one added later, is an
    /// open or won dispute, which leaves the payment as it was: a payment is only reversed on a status that is known to
    /// take the money back.
    /// </summary>
    /// <param name="status">The dispute status word; may be <see langword="null"/>.</param>
    /// <returns><see langword="true"/> for <c>lost</c>, <c>accepted</c> and <c>arbitration_lost</c>.</returns>
    public static bool IsChargedBack(string? status)
    {
        return status is Lost or Accepted or ArbitrationLost;
    }
}
