namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;

/// <summary>
/// One Checkout.com webhook event, as the plugin understands it. An event is only a hint that a payment probably
/// changed: it never settles anything, the host reads the page from Checkout.com itself.
/// </summary>
/// <param name="Type">The event type, for example <c>payment_approved</c>; may be <see langword="null"/>.</param>
/// <param name="Reference">
/// The reference of the payment, which is the order number the page was created with; may be <see langword="null"/>.
/// </param>
/// <param name="PaymentReference">
/// The reference of the payment a dispute event is about, which is the order number the page was created with; may be
/// <see langword="null"/>.
/// </param>
internal sealed record CheckoutComWebhookEvent(string? Type, string? Reference, string? PaymentReference = null)
{
    /// <summary>The prefix of every payment event type.</summary>
    private const string PaymentPrefix = "payment_";

    /// <summary>The prefix of every dispute event type.</summary>
    private const string DisputePrefix = "dispute_";

    /// <summary>
    /// Gets the order number the host should read because of this event: the reference of a payment event, or the
    /// payment reference of a dispute event, because a charge-back changes what the status read answers. It is
    /// <see langword="null"/> for every other event, which is acknowledged and not acted on.
    /// </summary>
    public string? OrderNumberToRead => Type switch
    {
        { } type when type.StartsWith(PaymentPrefix, StringComparison.Ordinal) => NamedOrNull(Reference),
        { } type when type.StartsWith(DisputePrefix, StringComparison.Ordinal) => NamedOrNull(PaymentReference),
        _ => null,
    };

    /// <summary>Keeps a reference that names an order and drops one that is empty.</summary>
    /// <param name="reference">The reference; may be <see langword="null"/>.</param>
    /// <returns>The reference, or <see langword="null"/> when it is empty or white space.</returns>
    private static string? NamedOrNull(string? reference)
    {
        return string.IsNullOrWhiteSpace(reference) ? null : reference;
    }
}
