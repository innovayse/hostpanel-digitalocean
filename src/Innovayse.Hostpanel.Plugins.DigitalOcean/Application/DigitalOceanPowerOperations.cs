using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Enums;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Exceptions;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Application;

/// <summary>
/// Start, stop, reboot, suspend and unsuspend. Every operation reads the droplet first and acts only when its state is
/// not already the wanted one, so a repeat is a success. A power off asks the system to shut down and cuts the power
/// only when that does not end. DigitalOcean has no suspension: a suspended droplet is powered off and carries the
/// <see cref="DigitalOceanTags.Suspended"/> tag, and a start, a reboot and a plan change are refused for it until the
/// tag is removed. The tag is written before the power off, so a client cannot start a droplet between the two steps.
/// </summary>
internal sealed class DigitalOceanPowerOperations
{
    /// <summary>
    /// Structured logger; it receives only service ids.
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>
    /// Initializes the operations.
    /// </summary>
    /// <param name="logger">Structured logger.</param>
    public DigitalOceanPowerOperations(ILogger logger)
    {
        _logger = logger;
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
        if (droplet.IsSuspended)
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
        if (droplet.IsSuspended)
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
    /// Suspends a droplet: tags it, then powers it off.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="service">The service and its droplet.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>AlreadyApplied</c> for a droplet that is tagged and off, otherwise <c>Succeeded</c> once both steps are
    /// in place.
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
        if (!droplet.IsSuspended)
        {
            var tagged = await api.AddTagAsync(droplet.Id, DigitalOceanTags.Suspended, ct);
            if (tagged.Failure is { } notTagged)
            {
                return DigitalOceanDropletAccess.ActionFor(notTagged);
            }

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
    /// Lifts a suspension by removing the tag. The droplet stays off until the host starts it.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="service">The service and its droplet.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>AlreadyApplied</c> for a droplet that is not tagged, otherwise the outcome of removing the tag.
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

        var droplet = loaded.Value;
        if (!droplet.IsSuspended)
        {
            return PanelActionResult.AlreadyDone();
        }

        var cleared = await api.RemoveTagAsync(droplet.Id, DigitalOceanTags.Suspended, ct);
        if (cleared.Failure is null)
        {
            _logger.LogInformation("DigitalOcean droplet of service {ServiceId} unsuspended.", service.ServiceId);
        }

        return DigitalOceanDropletAccess.ActionFor(cleared, PanelActionResult.Done());
    }
}
