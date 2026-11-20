using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Enums;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Exceptions;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Application;

/// <summary>
/// Start, stop, reboot, suspend and unsuspend. Every operation reads the droplet first and acts only when its state is
/// not already the wanted one, so a repeat is a success. A power off asks the system to shut down and cuts the power
/// only when that does not end. DigitalOcean has no suspension: a suspended service is marked in the plugin's own store
/// (<see cref="IDigitalOceanServiceState"/>) and its droplet is powered off, and a start, a reboot and a plan change
/// are refused for it until the mark is cleared. The mark is written before the power off, so a client cannot start a
/// droplet between the two steps.
/// </summary>
internal sealed class DigitalOceanPowerOperations
{
    /// <summary>
    /// Structured logger; it receives only service ids.
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>
    /// Where the suspension of a service is kept.
    /// </summary>
    private readonly IDigitalOceanServiceState _state;

    /// <summary>
    /// Initializes the operations.
    /// </summary>
    /// <param name="logger">Structured logger.</param>
    /// <param name="state">Where the suspension of a service is kept.</param>
    public DigitalOceanPowerOperations(ILogger logger, IDigitalOceanServiceState state)
    {
        _logger = logger;
        _state = state;
    }

    /// <summary>
    /// Powers a droplet on.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="service">The service and its droplet.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>AlreadyApplied</c> for a running droplet, <c>AccessDenied</c> for a suspended one, otherwise the outcome of
    /// the power on.
    /// </returns>
    /// <exception cref="DigitalOceanApiException">
    /// The droplet is busy, or the platform answered something that leaves the outcome unknown.
    /// </exception>
    public async Task<PanelActionResult> StartAsync(IDigitalOceanApi api, PanelService service, CancellationToken ct)
    {
        var loaded = await DigitalOceanDropletAccess.LoadAsync(api, service, ct);
        if (loaded.Failure is { } missing)
        {
            return DigitalOceanDropletAccess.ActionFor(missing);
        }

        var droplet = loaded.Value;
        if (await _state.IsSuspendedAsync(service.ServiceId, ct))
        {
            return PanelActionResult.Refused(PanelRefusalReason.AccessDenied);
        }

        if (droplet.Status == DigitalOceanDropletStatus.Active)
        {
            return PanelActionResult.AlreadyDone();
        }

        DigitalOceanDropletAccess.RequireSettled(droplet);
        var started = await api.PowerOnAsync(droplet.Id, ct);
        if (started.Failure is null)
        {
            _logger.LogInformation("DigitalOcean droplet of service {ServiceId} powered on.", service.ServiceId);
        }

        return DigitalOceanDropletAccess.ActionFor(started, PanelActionResult.Done());
    }

    /// <summary>
    /// Powers a droplet off.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="service">The service and its droplet.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><c>AlreadyApplied</c> for a droplet that is off, otherwise the outcome of the power off.</returns>
    /// <exception cref="DigitalOceanApiException">
    /// The droplet is busy, or the platform answered something that leaves the outcome unknown.
    /// </exception>
    public async Task<PanelActionResult> StopAsync(IDigitalOceanApi api, PanelService service, CancellationToken ct)
    {
        var loaded = await DigitalOceanDropletAccess.LoadAsync(api, service, ct);
        if (loaded.Failure is { } missing)
        {
            return DigitalOceanDropletAccess.ActionFor(missing);
        }

        var droplet = loaded.Value;
        if (droplet.Status == DigitalOceanDropletStatus.Off)
        {
            return PanelActionResult.AlreadyDone();
        }

        DigitalOceanDropletAccess.RequireSettled(droplet);
        var stopped = await api.PowerOffAsync(droplet.Id, ct);
        if (stopped.Failure is null)
        {
            _logger.LogInformation("DigitalOcean droplet of service {ServiceId} powered off.", service.ServiceId);
        }

        return DigitalOceanDropletAccess.ActionFor(stopped, PanelActionResult.Done());
    }

    /// <summary>
    /// Restarts a droplet.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="service">The service and its droplet.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>AccessDenied</c> for a suspended droplet, <c>Other</c> for a droplet that is off (it is started, not
    /// restarted), otherwise the outcome of the reboot.
    /// </returns>
    /// <exception cref="DigitalOceanApiException">
    /// The droplet is busy, or the platform answered something that leaves the outcome unknown.
    /// </exception>
    public async Task<PanelActionResult> RebootAsync(IDigitalOceanApi api, PanelService service, CancellationToken ct)
    {
        var loaded = await DigitalOceanDropletAccess.LoadAsync(api, service, ct);
        if (loaded.Failure is { } missing)
        {
            return DigitalOceanDropletAccess.ActionFor(missing);
        }

        var droplet = loaded.Value;
        if (await _state.IsSuspendedAsync(service.ServiceId, ct))
        {
            return PanelActionResult.Refused(PanelRefusalReason.AccessDenied);
        }

        DigitalOceanDropletAccess.RequireSettled(droplet);
        if (droplet.Status == DigitalOceanDropletStatus.Off)
        {
            return PanelActionResult.Refused(PanelRefusalReason.Other);
        }

        var rebooted = await api.RebootAsync(droplet.Id, ct);
        if (rebooted.Failure is null)
        {
            _logger.LogInformation("DigitalOcean droplet of service {ServiceId} rebooted.", service.ServiceId);
        }

        return DigitalOceanDropletAccess.ActionFor(rebooted, PanelActionResult.Done());
    }

    /// <summary>
    /// Suspends a droplet: marks the service as suspended, then powers the droplet off.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="service">The service and its droplet.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>AlreadyApplied</c> for a service that is marked and a droplet that is off, otherwise <c>Succeeded</c> once
    /// both steps are in place.
    /// </returns>
    /// <exception cref="DigitalOceanApiException">
    /// The droplet is busy, or the platform answered something that leaves the outcome unknown.
    /// </exception>
    public async Task<PanelActionResult> SuspendAsync(IDigitalOceanApi api, PanelService service, CancellationToken ct)
    {
        var loaded = await DigitalOceanDropletAccess.LoadAsync(api, service, ct);
        if (loaded.Failure is { } missing)
        {
            return DigitalOceanDropletAccess.ActionFor(missing);
        }

        var droplet = loaded.Value;
        DigitalOceanDropletAccess.RequireSettled(droplet);
        var changed = false;
        if (!await _state.IsSuspendedAsync(service.ServiceId, ct))
        {
            await _state.SetSuspendedAsync(service.ServiceId, true, ct);
            changed = true;
        }

        if (droplet.Status == DigitalOceanDropletStatus.Active)
        {
            var stopped = await api.PowerOffAsync(droplet.Id, ct);
            if (stopped.Failure is { } notStopped)
            {
                return DigitalOceanDropletAccess.ActionFor(notStopped);
            }

            changed = true;
        }

        if (changed)
        {
            _logger.LogInformation("DigitalOcean droplet of service {ServiceId} suspended.", service.ServiceId);
        }

        return changed ? PanelActionResult.Done() : PanelActionResult.AlreadyDone();
    }

    /// <summary>
    /// Lifts a suspension by clearing the mark. The droplet stays off until the host starts it.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="service">The service and its droplet.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>AlreadyApplied</c> for a service that is not suspended, otherwise <c>Succeeded</c>.
    /// </returns>
    /// <exception cref="DigitalOceanApiException">
    /// The droplet is busy, or the platform answered something that leaves the outcome unknown.
    /// </exception>
    public async Task<PanelActionResult> UnsuspendAsync(
        IDigitalOceanApi api,
        PanelService service,
        CancellationToken ct)
    {
        var loaded = await DigitalOceanDropletAccess.LoadAsync(api, service, ct);
        if (loaded.Failure is { } missing)
        {
            return DigitalOceanDropletAccess.ActionFor(missing);
        }

        if (!await _state.IsSuspendedAsync(service.ServiceId, ct))
        {
            return PanelActionResult.AlreadyDone();
        }

        await _state.SetSuspendedAsync(service.ServiceId, false, ct);
        _logger.LogInformation("DigitalOcean droplet of service {ServiceId} unsuspended.", service.ServiceId);
        return PanelActionResult.Done();
    }
}
