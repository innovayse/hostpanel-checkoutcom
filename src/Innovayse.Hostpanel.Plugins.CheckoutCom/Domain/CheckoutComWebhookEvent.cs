namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;

/// <summary>
/// One Checkout.com webhook event, as the plugin understands it. An event is only a hint that a payment probably
/// changed: it never settles anything, the host reads the page from Checkout.com itself.
/// </summary>
/// <param name="Type">The event type, for example <c>payment_approved</c>; may be <see langword="null"/>.</param>
/// <param name="Reference">
/// The reference of the payment, which is the order number the page was created with; may be <see langword="null"/>.
/// </param>
internal sealed record CheckoutComWebhookEvent(string? Type, string? Reference)
{
    /// <summary>The prefix of every payment event type.</summary>
    private const string PaymentPrefix = "payment_";

    /// <summary>
    /// Gets the order number the host should read because of this event: the reference of a payment event. It is
    /// <see langword="null"/> for every other event, which is acknowledged and not acted on.
    /// </summary>
    public string? OrderNumberToRead =>
        Type is { } type
        && type.StartsWith(PaymentPrefix, StringComparison.Ordinal)
        && !string.IsNullOrWhiteSpace(Reference)
            ? Reference
            : null;
}
