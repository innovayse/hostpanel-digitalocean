namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Application.Interfaces;

/// <summary>
/// What the plugin remembers about a service that DigitalOcean has no place for: whether the host suspended it, and
/// whether a plan change powered it off while it was running. It lives in the plugin's own store, keyed by the host's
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
    /// Removes every mark of a service, so a deleted service leaves no key behind in the store.
    /// </summary>
    /// <param name="serviceId">The host's id of the service.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the store holds no mark of the service.</returns>
    Task ClearAsync(int serviceId, CancellationToken ct);
}
