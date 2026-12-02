using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain;
using Innovayse.Hostpanel.Plugins.CheckoutCom.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.CheckoutCom.Application;

/// <summary>
/// Keeps, in the plugin's own store, which hosted payments page was created for which order number. A payment event
/// carries the order number but not the page id the host knows the order by, and the plugin reuses an open page for a
/// retried creation, so both read the page id back from here.
/// </summary>
/// <remarks>
/// Every entry expires after <see cref="Retention"/>, so the host's cap of <see cref="PluginStoreLimits.MaxKeys"/> keys
/// bounds the orders of the last days, not the orders of all time. The entry is a hint and nothing depends on it: when
/// it is missing the host's polling settles the payment, and a retry creates a new page. A write beyond the cap is
/// raised as the host's <see cref="PluginStoreQuotaException"/>.
/// </remarks>
internal sealed class CheckoutComPageStore
{
    /// <summary>
    /// How long an entry is kept: a hosted payments page lapses within days, and a payment event after that names a
    /// page nobody can pay any more.
    /// </summary>
    public static readonly TimeSpan Retention = TimeSpan.FromDays(7);

    /// <summary>The plugin's own store, with the expiry.</summary>
    private readonly IPluginStoreAdvanced _store;

    /// <summary>Initializes the page store.</summary>
    /// <param name="store">The plugin's own store, which the host provides to a plugin that asks for it.</param>
    /// <exception cref="InvalidOperationException">
    /// The store is only an <see cref="IPluginStore"/>: the host is older than the plugin's <c>minHostVersion</c> and
    /// cannot expire the plugin's values, so the plugin does not start instead of filling the store for good.
    /// </exception>
    public CheckoutComPageStore(IPluginStore store)
    {
        _store = store as IPluginStoreAdvanced
            ?? throw new InvalidOperationException(
                "The host's plugin store cannot expire values. The Checkout.com plugin needs a Hostpanel release "
                + "that provides the advanced plugin store (0.10.0 or later).");
    }

    /// <summary>Finds the page created for an order number.</summary>
    /// <param name="mode">The mode the page was created in.</param>
    /// <param name="orderNumber">The host's order number.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The page id, or <see langword="null"/> when none is remembered.</returns>
    public async Task<string?> FindAsync(CheckoutComMode mode, string orderNumber, CancellationToken ct)
    {
        var pageId = await _store.GetAsync(CheckoutComPageLinks.StoreKey(mode, orderNumber), ct);
        return string.IsNullOrWhiteSpace(pageId) ? null : pageId;
    }

    /// <summary>Remembers the page created for an order number, replacing an earlier one.</summary>
    /// <param name="mode">The mode the page was created in.</param>
    /// <param name="orderNumber">The host's order number.</param>
    /// <param name="pageId">The page id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the entry is written.</returns>
    /// <exception cref="PluginStoreQuotaException">The host's store is full.</exception>
    public async Task RememberAsync(CheckoutComMode mode, string orderNumber, string pageId, CancellationToken ct)
    {
        await _store.SetAsync(CheckoutComPageLinks.StoreKey(mode, orderNumber), pageId, Retention, ct);
    }
}
