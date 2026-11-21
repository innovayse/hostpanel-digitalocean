using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Results;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Enums;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Exceptions;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Application;

/// <summary>
/// Create, terminate and change plan. A create is keyed on the droplet name and the tag of the service: a droplet the
/// service tagged that holds the name is the earlier attempt and is answered <c>AlreadyApplied</c>, once the platform
/// has finished creating it. DigitalOcean keeps no name unique, so another droplet with the same name is no reason to
/// refuse. A terminate really deletes the droplet, because DigitalOcean bills it until it is gone, and a droplet is
/// only treated as gone when the platform itself answers that it does not exist. A terminate for a service the host
/// never got a reference for deletes the one droplet that carries the tag of the service, and throws, deleting nothing,
/// when more than one does. A rebuild and a root password reset only find out whether the droplet exists: DigitalOcean
/// cannot apply a password to an existing droplet, so they answer <c>NotSupported</c> for a droplet that is there.
/// </summary>
internal sealed class DigitalOceanLifecycleOperations
{
    /// <summary>
    /// Structured logger; it receives only service ids.
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>
    /// Where the suspension of a service and the mark of a plan change in progress are kept.
    /// </summary>
    private readonly IDigitalOceanServiceState _state;

    /// <summary>
    /// Deletes the firewall of a service once its droplet is gone.
    /// </summary>
    private readonly DigitalOceanFirewallOperations _firewalls;

    /// <summary>
    /// Initializes the operations.
    /// </summary>
    /// <param name="logger">Structured logger.</param>
    /// <param name="state">Where the state of a service is kept.</param>
    /// <param name="firewalls">Deletes the firewall of a service once its droplet is gone.</param>
    public DigitalOceanLifecycleOperations(
        ILogger logger,
        IDigitalOceanServiceState state,
        DigitalOceanFirewallOperations firewalls)
    {
        _logger = logger;
        _state = state;
        _firewalls = firewalls;
    }

    /// <summary>
    /// Creates a droplet, or finds the one an earlier attempt created.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="context">The create.</param>
    /// <param name="settings">
    /// The settings of the plugin with the choices of the product laid over them, or <see langword="null"/> when a
    /// setting or a choice cannot be understood.
    /// </param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The droplet, or a refusal. The requested root password goes to the droplet in its first boot configuration, so
    /// the answer never holds a generated one.
    /// </returns>
    /// <exception cref="DigitalOceanApiException">
    /// The platform answered something that leaves the outcome unknown, or the droplet of an earlier attempt vanished
    /// while it was awaited.
    /// </exception>
    public async Task<ValueResult<VirtualServerInstance, PanelRefusalReason>> CreateAsync(
        IDigitalOceanApi api,
        VirtualServerCreateContext context,
        DigitalOceanSettings? settings,
        CancellationToken ct)
    {
        if (!DigitalOceanNames.IsValid(context.Name))
        {
            return Refused(PanelRefusalReason.NameInvalid);
        }

        if (!DigitalOceanSlugs.IsValid(context.Plan.Name))
        {
            return Refused(PanelRefusalReason.PackageUnknown);
        }

        if (!DigitalOceanSlugs.IsValid(context.ImageId))
        {
            return Refused(PanelRefusalReason.ImageUnknown);
        }

        if (!DigitalOceanUserData.IsValidPassword(context.RootPassword))
        {
            return Refused(PanelRefusalReason.PasswordRejected);
        }

        if (settings?.Region is not { } region || !DigitalOceanSlugs.IsValid(region))
        {
            return Refused(PanelRefusalReason.Other);
        }

        if (context.SshPublicKey is { } key && !DigitalOceanUserData.IsValidKey(key))
        {
            return Refused(PanelRefusalReason.Other);
        }

        var existing = await api.ListServiceDropletsAsync(context.Service.ServiceId, ct);
        if (existing.Failure is { } lookup)
        {
            return Refused(DigitalOceanErrors.ToRefusal(lookup));
        }

        if (existing.Value.FirstOrDefault(droplet => droplet.Name == context.Name) is { } earlier)
        {
            return await EarlierAttemptAsync(api, earlier, ct);
        }

        var plan = await api.FindPlanAsync(context.Plan.Name, region, ct);
        if (plan.Failure is { } planFailure)
        {
            return Refused(DigitalOceanErrors.ToRefusal(planFailure, PanelRefusalReason.PackageUnknown));
        }

        var image = await api.FindImageAsync(context.ImageId, ct);
        if (image.Failure is { } imageFailure)
        {
            return Refused(DigitalOceanErrors.ToRefusal(imageFailure, PanelRefusalReason.ImageUnknown));
        }

        var order = new DigitalOceanNewDroplet(
            context.Name,
            region,
            context.Plan.Name,
            context.ImageId,
            context.Service.ServiceId,
            DigitalOceanUserData.Build(context.RootPassword, context.SshPublicKey),
            settings.Droplet);
        var created = await api.CreateDropletAsync(order, ct);
        if (created.Failure is { } failure)
        {
            return Refused(DigitalOceanErrors.ToRefusal(failure));
        }

        _logger.LogInformation("DigitalOcean droplet created for service {ServiceId}.", context.Service.ServiceId);
        return ValueResult<VirtualServerInstance, PanelRefusalReason>.Done(Instance(created.Value));
    }

    /// <summary>
    /// Deletes a droplet for good. A service the host never got a reference for is looked up by the tag of the service,
    /// because a create that ended before its answer reached the host can have left a droplet that bills.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="service">The service and its droplet.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>Succeeded</c> when a droplet was deleted now, <c>AlreadyApplied</c> when the platform holds no such droplet,
    /// <c>Refused</c> when the platform refused and the droplet is still there.
    /// </returns>
    /// <exception cref="DigitalOceanApiException">
    /// The platform answered something that leaves the outcome unknown, or the service has no reference and more than
    /// one droplet carries its tag.
    /// </exception>
    public async Task<PanelActionResult> TerminateAsync(
        IDigitalOceanApi api,
        PanelService service,
        CancellationToken ct)
    {
        if (DigitalOceanReferences.TryParse(service.ProvisioningRef, out var id))
        {
            return await DeleteAsync(api, service, id, ct);
        }

        if (!string.IsNullOrWhiteSpace(service.ProvisioningRef))
        {
            return PanelActionResult.AlreadyDone();
        }

        var found = await DigitalOceanDropletAccess.FindByTagAsync(api, service, ct);
        return found.Failure switch
        {
            null => await DeleteAsync(api, service, found.Value.Id, ct),
            DigitalOceanFailure.NotFound => PanelActionResult.AlreadyDone(),
            { } lookup => PanelActionResult.Refused(DigitalOceanErrors.ToRefusal(lookup)),
        };
    }

    /// <summary>
    /// Moves a droplet to another size. The droplet is powered off, resized and powered on again if it was running, so
    /// it ends as it began. Whether the disk grows to the size of the new plan is the operator's setting, because the
    /// platform cannot undo it; a plan with a smaller disk than the droplet has now is refused either way. A running
    /// droplet is marked in the plugin's store (<see cref="IDigitalOceanServiceState.SetAwaitingPowerOnAsync"/>) before
    /// it is powered off and the mark is cleared after it is powered on, so a retry that finds the droplet off, on the
    /// new size or not, still starts it again. When the platform refuses the power off or the resize outright, the
    /// retry would meet the same refusal, so the droplet is started again if it was stopped, the mark is cleared, and
    /// the refusal is the answer.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="context">The droplet and the plan.</param>
    /// <param name="settings">
    /// The settings of the plugin with the choices of the product laid over them, or <see langword="null"/> when a
    /// setting or a choice cannot be understood.
    /// </param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>AlreadyApplied</c> for a droplet already on the plan and running as it should, <c>PackageUnknown</c> for a
    /// plan that cannot be ordered, otherwise the outcome of the move.
    /// </returns>
    /// <exception cref="DigitalOceanApiException">
    /// The droplet is busy, or the platform answered something that leaves the outcome unknown.
    /// </exception>
    public async Task<PanelActionResult> ChangePlanAsync(
        IDigitalOceanApi api,
        PanelChangePackageContext context,
        DigitalOceanSettings? settings,
        CancellationToken ct)
    {
        var loaded = await DigitalOceanDropletAccess.LoadAsync(api, context.Service, ct);
        if (loaded.Failure is { } missing)
        {
            return DigitalOceanDropletAccess.ActionFor(missing);
        }

        if (settings is null)
        {
            return PanelActionResult.Refused(PanelRefusalReason.Other);
        }

        var droplet = loaded.Value;
        var serviceId = context.Service.ServiceId;
        if (await _state.IsSuspendedAsync(serviceId, ct))
        {
            return PanelActionResult.Refused(PanelRefusalReason.AccessDenied);
        }

        var awaiting = await _state.IsAwaitingPowerOnAsync(serviceId, ct);
        var onPlan = droplet.SizeSlug == context.Package.Name;
        if (onPlan && !awaiting)
        {
            return PanelActionResult.AlreadyDone();
        }

        if (!onPlan && await RefuseOrNullAsync(api, droplet, context.Package.Name, ct) is { } refusal)
        {
            return refusal;
        }

        DigitalOceanDropletAccess.RequireSettled(droplet);
        var running = droplet.Status == DigitalOceanDropletStatus.Active;
        var wasRunning = running || awaiting;
        if (!onPlan)
        {
            var move = new DigitalOceanPlanMove(
                droplet,
                serviceId,
                context.Package.Name,
                settings.ResizeDisk,
                wasRunning,
                awaiting);
            if (await MoveAsync(api, move, ct) is { } notMoved)
            {
                return notMoved;
            }

            running = false;
        }

        if (wasRunning && await RestoreAsync(api, droplet, serviceId, running, ct) is { } notRestored)
        {
            return notRestored;
        }

        _logger.LogInformation("DigitalOcean droplet of service {ServiceId} moved to another plan.", serviceId);
        return PanelActionResult.Done();
    }

    /// <summary>
    /// Answers a rebuild or a root password reset. DigitalOcean cannot apply the password the host asks for to a
    /// droplet that exists: its rebuild action takes no first boot configuration and its password reset action mails a
    /// password nobody can read back. Pretending would leave the host believing a password was set that was not, so the
    /// operation is not supported, and nothing is changed.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="service">The service and its droplet.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><c>NotFound</c> for a droplet the platform does not hold, otherwise <c>NotSupported</c>.</returns>
    /// <exception cref="DigitalOceanApiException">
    /// The platform answered something that leaves the outcome unknown.
    /// </exception>
    public async Task<ValueResult<VirtualServerRootPassword, PanelRefusalReason>> PasswordNotSupportedAsync(
        IDigitalOceanApi api,
        PanelService service,
        CancellationToken ct)
    {
        var loaded = await DigitalOceanDropletAccess.LoadAsync(api, service, ct);
        return loaded.Failure is { } missing
            ? DigitalOceanDropletAccess.ValueFor<VirtualServerRootPassword>(missing)
            : ValueResult<VirtualServerRootPassword, PanelRefusalReason>.NotSupported();
    }

    /// <summary>
    /// Builds a refused create.
    /// </summary>
    /// <param name="reason">Why.</param>
    /// <returns>The refusal.</returns>
    private static ValueResult<VirtualServerInstance, PanelRefusalReason> Refused(PanelRefusalReason reason)
    {
        return ValueResult<VirtualServerInstance, PanelRefusalReason>.Refused(reason);
    }

    /// <summary>
    /// Describes a droplet the way the host stores a virtual server.
    /// </summary>
    /// <param name="droplet">The droplet.</param>
    /// <returns>The reference and the addresses the platform knows so far; no generated password.</returns>
    private static VirtualServerInstance Instance(DigitalOceanDroplet droplet)
    {
        return new VirtualServerInstance(droplet.Reference, droplet.Ipv4Address, droplet.Ipv6Address, null);
    }

    /// <summary>
    /// Checks that a droplet may be moved to a plan.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="droplet">The droplet.</param>
    /// <param name="plan">The slug of the plan the host asked for.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The refusal, or <see langword="null"/> when the move may go ahead.</returns>
    private static async Task<PanelActionResult?> RefuseOrNullAsync(
        IDigitalOceanApi api,
        DigitalOceanDroplet droplet,
        string plan,
        CancellationToken ct)
    {
        if (!DigitalOceanSlugs.IsValid(plan))
        {
            return PanelActionResult.Refused(PanelRefusalReason.PackageUnknown);
        }

        var found = await api.FindPlanAsync(plan, null, ct);
        if (found.Failure is { } failure)
        {
            return PanelActionResult.Refused(DigitalOceanErrors.ToRefusal(failure, PanelRefusalReason.PackageUnknown));
        }

        var shrinks = found.Value.DiskBytes is { } target && droplet.DiskBytes is { } current && target < current;
        return shrinks ? PanelActionResult.Refused(PanelRefusalReason.Other) : null;
    }

    /// <summary>
    /// Powers a droplet off when it runs, and resizes it. A droplet that was running is marked first, so the mark is
    /// there before the power goes. A step the platform refuses cleanly after the mark was written is final, so the
    /// droplet is put back as it was (see <see cref="RefusedMoveAsync"/>).
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="move">The droplet and the plan it is moved to.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The refusal of the first step that was refused, or <see langword="null"/> when the droplet moved.
    /// </returns>
    /// <exception cref="DigitalOceanApiException">
    /// The platform answered something that leaves the outcome unknown.
    /// </exception>
    private async Task<PanelActionResult?> MoveAsync(
        IDigitalOceanApi api,
        DigitalOceanPlanMove move,
        CancellationToken ct)
    {
        if (move.WasRunning && !move.Marked)
        {
            await _state.SetAwaitingPowerOnAsync(move.ServiceId, true, ct);
        }

        var off = move.Droplet.Status != DigitalOceanDropletStatus.Active;
        if (!off)
        {
            var stopped = await api.PowerOffAsync(move.Droplet.Id, ct);
            if (stopped.Failure is { } notStopped)
            {
                return await RefusedMoveAsync(api, move, off, notStopped, ct);
            }

            off = true;
        }

        var resized = await api.ResizeAsync(move.Droplet.Id, move.Plan, move.GrowDisk, ct);
        return resized.Failure is { } notResized
            ? await RefusedMoveAsync(api, move, off, notResized, ct)
            : null;
    }

    /// <summary>
    /// Answers a power off or a resize the platform refused. A clean refusal is final: the retry would meet the same
    /// refusal, and the droplet must not be left off or marked. So a droplet that was running is powered on again if
    /// it is off now (a refused power off left it running), and the mark is cleared. If powering it on is itself
    /// refused, the mark stays and that refusal is the answer, so a retry can still put the droplet back.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="move">The droplet, as it was read before the change, and the plan.</param>
    /// <param name="off">Whether the droplet is off now.</param>
    /// <param name="refusal">Why the platform refused the step.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The refusal of the step, or the refusal of putting the droplet back.</returns>
    /// <exception cref="DigitalOceanApiException">
    /// The platform answered something that leaves the outcome unknown.
    /// </exception>
    private async Task<PanelActionResult> RefusedMoveAsync(
        IDigitalOceanApi api,
        DigitalOceanPlanMove move,
        bool off,
        DigitalOceanFailure refusal,
        CancellationToken ct)
    {
        if (!move.WasRunning)
        {
            return DigitalOceanDropletAccess.ActionFor(refusal);
        }

        if (off)
        {
            var started = await api.PowerOnAsync(move.Droplet.Id, ct);
            if (started.Failure is { } notStarted)
            {
                return DigitalOceanDropletAccess.ActionFor(notStarted);
            }
        }

        await _state.SetAwaitingPowerOnAsync(move.ServiceId, false, ct);
        return DigitalOceanDropletAccess.ActionFor(refusal);
    }

    /// <summary>
    /// Starts a droplet a plan change stopped, and clears the mark.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="droplet">The droplet.</param>
    /// <param name="serviceId">The host's id of the service.</param>
    /// <param name="running">Whether the droplet runs now.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The refusal of powering the droplet on, or <see langword="null"/> when both steps are done.</returns>
    private async Task<PanelActionResult?> RestoreAsync(
        IDigitalOceanApi api,
        DigitalOceanDroplet droplet,
        int serviceId,
        bool running,
        CancellationToken ct)
    {
        if (!running)
        {
            var started = await api.PowerOnAsync(droplet.Id, ct);
            if (started.Failure is { } notStarted)
            {
                return DigitalOceanDropletAccess.ActionFor(notStarted);
            }
        }

        await _state.SetAwaitingPowerOnAsync(serviceId, false, ct);
        return null;
    }

    /// <summary>
    /// Deletes a droplet, then the firewall the plugin made for its service, and clears the marks of the service. One
    /// the platform says is not there is already gone.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="service">The service, for the log line.</param>
    /// <param name="id">The platform's id of the droplet.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>Succeeded</c> when the droplet was deleted now, <c>AlreadyApplied</c> when the platform holds none,
    /// <c>Refused</c> when the platform refused and the droplet is still there.
    /// </returns>
    private async Task<PanelActionResult> DeleteAsync(
        IDigitalOceanApi api,
        PanelService service,
        long id,
        CancellationToken ct)
    {
        var result = await api.DeleteDropletAsync(id, ct);
        if (result.Failure == DigitalOceanFailure.NotFound)
        {
            await _firewalls.ReleaseAsync(api, service.ServiceId, ct);
            await _state.ClearAsync(service.ServiceId, ct);
            return PanelActionResult.AlreadyDone();
        }

        if (result.Failure is { } failure)
        {
            return PanelActionResult.Refused(DigitalOceanErrors.ToRefusal(failure));
        }

        await _firewalls.ReleaseAsync(api, service.ServiceId, ct);
        await _state.ClearAsync(service.ServiceId, ct);
        _logger.LogInformation("DigitalOcean droplet of service {ServiceId} deleted.", service.ServiceId);
        return PanelActionResult.Done();
    }

    /// <summary>
    /// Answers a create that found the droplet its own service tagged under the name, waiting first for the platform to
    /// finish creating it.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="earlier">The droplet that holds the name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>AlreadyApplied</c> with the droplet's reference and its addresses, or the refusal that read it.
    /// </returns>
    /// <exception cref="DigitalOceanApiException">
    /// The droplet is still being created at the deadline, or vanished while it was awaited.
    /// </exception>
    private static async Task<ValueResult<VirtualServerInstance, PanelRefusalReason>> EarlierAttemptAsync(
        IDigitalOceanApi api,
        DigitalOceanDroplet earlier,
        CancellationToken ct)
    {
        var droplet = earlier;
        if (droplet.Status == DigitalOceanDropletStatus.New)
        {
            var settled = await api.WaitUntilCreatedAsync(droplet.Id, ct);
            if (settled.Failure is { } failure)
            {
                return Refused(DigitalOceanErrors.ToRefusal(failure));
            }

            droplet = settled.Value;
        }

        return ValueResult<VirtualServerInstance, PanelRefusalReason>.AlreadyDone(Instance(droplet));
    }
}
