using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Application.Interfaces;

/// <summary>
/// What the plugin remembers about a service that DigitalOcean has no place for: whether the host suspended it,
/// whether a plan change powered it off while it was running, and the action of a snapshot or a restore it is
/// waiting for, and whether it created a cloud firewall. It lives in the plugin's own store, keyed by the host's
/// service id, so a droplet tag someone else wrote is never touched and the customer's tag list stays clean.
/// </summary>
internal interface IDigitalOceanServiceState
{
    /// <summary>
    /// Tells whether the host suspended a service.
    /// </summary>
    /// <param name="serviceId">The host's id of the service.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="true"/> when the service is suspended.</returns>
    Task<bool> IsSuspendedAsync(int serviceId, CancellationToken ct);

    /// <summary>
    /// Records that a service is suspended, or that it no longer is.
    /// </summary>
    /// <param name="serviceId">The host's id of the service.</param>
    /// <param name="suspended"><see langword="true"/> to mark it suspended, <see langword="false"/> to clear it.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the store holds the new state.</returns>
    Task SetSuspendedAsync(int serviceId, bool suspended, CancellationToken ct);

    /// <summary>
    /// Tells whether a plan change powered the droplet of a service off while it was running and has yet to power it
    /// on again.
    /// </summary>
    /// <param name="serviceId">The host's id of the service.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="true"/> when the droplet is to be powered on again.</returns>
    Task<bool> IsAwaitingPowerOnAsync(int serviceId, CancellationToken ct);

    /// <summary>
    /// Records that the droplet of a service is to be powered on again after a plan change, or that it no longer is.
    /// </summary>
    /// <param name="serviceId">The host's id of the service.</param>
    /// <param name="awaiting"><see langword="true"/> to set the mark, <see langword="false"/> to clear it.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the store holds the new state.</returns>
    Task SetAwaitingPowerOnAsync(int serviceId, bool awaiting, CancellationToken ct);

    /// <summary>
    /// Reads the action of the long running operation of a kind that the plugin started for a service and has not seen
    /// end. The platform holds a droplet for one action at a time, so there is at most one per service and kind.
    /// </summary>
    /// <param name="serviceId">The host's id of the service.</param>
    /// <param name="kind">The kind of operation.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The action, or <see langword="null"/> when none is stored.</returns>
    Task<DigitalOceanPendingAction?> GetPendingAsync(int serviceId, DigitalOceanPendingKind kind, CancellationToken ct);

    /// <summary>
    /// Stores the action of a long running operation, so a repeat of the host's call finds it.
    /// </summary>
    /// <param name="serviceId">The host's id of the service.</param>
    /// <param name="kind">The kind of operation.</param>
    /// <param name="action">The action the platform accepted.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the store holds the action.</returns>
    Task SetPendingAsync(
        int serviceId,
        DigitalOceanPendingKind kind,
        DigitalOceanPendingAction action,
        CancellationToken ct);

    /// <summary>
    /// Forgets the action of a long running operation, because it ended.
    /// </summary>
    /// <param name="serviceId">The host's id of the service.</param>
    /// <param name="kind">The kind of operation.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the store holds no such action.</returns>
    Task ClearPendingAsync(int serviceId, DigitalOceanPendingKind kind, CancellationToken ct);

    /// <summary>
    /// Tells whether the plugin created a cloud firewall for a service and has not deleted it.
    /// </summary>
    /// <param name="serviceId">The host's id of the service.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="true"/> when the plugin made a firewall for the service.</returns>
    Task<bool> HasFirewallAsync(int serviceId, CancellationToken ct);

    /// <summary>
    /// Records that the plugin created a cloud firewall for a service, or that it deleted it.
    /// </summary>
    /// <param name="serviceId">The host's id of the service.</param>
    /// <param name="exists"><see langword="true"/> to set the mark, <see langword="false"/> to clear it.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the store holds the new state.</returns>
    Task SetFirewallAsync(int serviceId, bool exists, CancellationToken ct);

    /// <summary>
    /// Removes every mark of a service, so a deleted service leaves no key behind in the store.
    /// </summary>
    /// <param name="serviceId">The host's id of the service.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the store holds no mark of the service.</returns>
    Task ClearAsync(int serviceId, CancellationToken ct);
}
