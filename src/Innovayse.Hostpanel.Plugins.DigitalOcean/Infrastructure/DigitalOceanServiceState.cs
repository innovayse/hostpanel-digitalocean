using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Enums;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Configuration;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure;

/// <summary>
/// Keeps the state of the services in the plugin's own store. A mark is a key that exists or does not.
/// </summary>
internal sealed class DigitalOceanServiceState : IDigitalOceanServiceState
{
    /// <summary>
    /// The plugin's own store, which the host keeps.
    /// </summary>
    private readonly IPluginStore _store;

    /// <summary>
    /// Initializes the state.
    /// </summary>
    /// <param name="store">The plugin's own store.</param>
    public DigitalOceanServiceState(IPluginStore store)
    {
        _store = store;
    }

    /// <inheritdoc/>
    public async Task<bool> IsSuspendedAsync(int serviceId, CancellationToken ct)
    {
        return await _store.GetAsync(DigitalOceanStoreKeys.Suspended(serviceId), ct) is not null;
    }

    /// <inheritdoc/>
    public Task SetSuspendedAsync(int serviceId, bool suspended, CancellationToken ct)
    {
        return MarkAsync(DigitalOceanStoreKeys.Suspended(serviceId), suspended, ct);
    }

    /// <inheritdoc/>
    public async Task<bool> IsAwaitingPowerOnAsync(int serviceId, CancellationToken ct)
    {
        return await _store.GetAsync(DigitalOceanStoreKeys.WasRunning(serviceId), ct) is not null;
    }

    /// <inheritdoc/>
    public Task SetAwaitingPowerOnAsync(int serviceId, bool awaiting, CancellationToken ct)
    {
        return MarkAsync(DigitalOceanStoreKeys.WasRunning(serviceId), awaiting, ct);
    }

    /// <inheritdoc/>
    public async Task<bool> HasFirewallAsync(int serviceId, CancellationToken ct)
    {
        return await _store.GetAsync(DigitalOceanStoreKeys.Firewall(serviceId), ct) is not null;
    }

    /// <inheritdoc/>
    public Task SetFirewallAsync(int serviceId, bool exists, CancellationToken ct)
    {
        return MarkAsync(DigitalOceanStoreKeys.Firewall(serviceId), exists, ct);
    }

    /// <inheritdoc/>
    public async Task<DigitalOceanPendingAction?> GetPendingAsync(
        int serviceId,
        DigitalOceanPendingKind kind,
        CancellationToken ct)
    {
        var text = await _store.GetAsync(DigitalOceanStoreKeys.Pending(serviceId, kind), ct);
        return DigitalOceanPendingAction.TryParse(text, out var action) ? action : null;
    }

    /// <inheritdoc/>
    public Task SetPendingAsync(
        int serviceId,
        DigitalOceanPendingKind kind,
        DigitalOceanPendingAction action,
        CancellationToken ct)
    {
        return _store.SetAsync(DigitalOceanStoreKeys.Pending(serviceId, kind), action.ToStoreValue(), ct);
    }

    /// <inheritdoc/>
    public async Task ClearPendingAsync(int serviceId, DigitalOceanPendingKind kind, CancellationToken ct)
    {
        await _store.RemoveAsync(DigitalOceanStoreKeys.Pending(serviceId, kind), ct);
    }

    /// <inheritdoc/>
    public async Task ClearAsync(int serviceId, CancellationToken ct)
    {
        await _store.RemoveAsync(DigitalOceanStoreKeys.Suspended(serviceId), ct);
        await _store.RemoveAsync(DigitalOceanStoreKeys.WasRunning(serviceId), ct);
        await _store.RemoveAsync(DigitalOceanStoreKeys.Firewall(serviceId), ct);
        await ClearPendingAsync(serviceId, DigitalOceanPendingKind.Snapshot, ct);
        await ClearPendingAsync(serviceId, DigitalOceanPendingKind.Restore, ct);
    }

    /// <summary>
    /// Sets or clears one mark.
    /// </summary>
    /// <param name="key">The key of the mark.</param>
    /// <param name="marked"><see langword="true"/> to write the key, <see langword="false"/> to remove it.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the store holds the new state.</returns>
    private async Task MarkAsync(string key, bool marked, CancellationToken ct)
    {
        if (marked)
        {
            await _store.SetAsync(key, DigitalOceanStoreKeys.Marked, ct);
        }
        else
        {
            await _store.RemoveAsync(key, ct);
        }
    }
}
