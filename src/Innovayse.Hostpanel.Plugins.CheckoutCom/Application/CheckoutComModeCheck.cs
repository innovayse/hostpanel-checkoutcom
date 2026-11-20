using Innovayse.Hostpanel.Plugins.CheckoutCom.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Application;

/// <summary>
/// Tells a payment page that never existed from one made in the other environment. Used when Checkout.com does not know
/// a page under the key of the current mode: if the key of the other mode is saved and Checkout.com knows the page
/// under it, the page was made in the other mode, which is a setup mistake the administrator must see, not a payment
/// that was never completed by the payer.
/// </summary>
internal sealed class CheckoutComModeCheck
{
    /// <summary>The mode the plugin is set to.</summary>
    private readonly CheckoutComMode _mode;

    /// <summary>
    /// Builds the client of the other mode when its key and account prefix are saved and fit the mode, otherwise
    /// answers <see langword="null"/>. Called only when the page is unknown, so a setting of the other mode that
    /// nothing needs is never read before then.
    /// </summary>
    private readonly Func<ICheckoutComApi?> _otherClient;

    /// <summary>Initializes the check.</summary>
    /// <param name="mode">The mode the plugin is set to.</param>
    /// <param name="otherClient">
    /// Builds the client of the other mode, or answers <see langword="null"/> when no usable key or account prefix of
    /// it is saved.
    /// </param>
    public CheckoutComModeCheck(CheckoutComMode mode, Func<ICheckoutComApi?> otherClient)
    {
        _mode = mode;
        _otherClient = otherClient;
    }

    /// <summary>
    /// Looks the page up under the key of the other mode. Only a missing page there counts as "not there"; any other
    /// answer (a refused key, a rate limit, an outage, a timeout) is raised by the client, so a question that was not
    /// answered is never read as a missing page.
    /// </summary>
    /// <param name="pageId">The payment page id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the page is not in the other mode, or no look was possible.</returns>
    /// <exception cref="CheckoutComRefusalException">The page exists under the other mode's key.</exception>
    public async Task ThrowWhenPageIsInOtherModeAsync(string pageId, CancellationToken ct)
    {
        if (_otherClient() is not { } client || await client.GetPaymentPageAsync(pageId, ct) is null)
        {
            return;
        }

        var other = CheckoutComModes.Other(_mode);
        throw new CheckoutComRefusalException(
            CheckoutComRefusalKind.ModeMismatch,
            $"Checkout.com: the payment page exists in {CheckoutComModes.Name(other)} mode, but the plugin is set " +
            $"to {CheckoutComModes.Name(_mode)} mode. Set the 'mode' setting to match the payment.");
    }
}
