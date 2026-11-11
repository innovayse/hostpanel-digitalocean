using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Results;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Application;

/// <summary>
/// Create, terminate, rebuild, change plan and reset the root password. A create is keyed on the droplet name and the
/// tag of the service: a droplet the service tagged that holds the name is the earlier attempt and is answered
/// <c>AlreadyApplied</c>. DigitalOcean keeps no name unique, so another droplet with the same name is no reason to
/// refuse. A terminate really deletes the droplet, because DigitalOcean bills it until it is gone, and a droplet is
/// only treated as gone when the platform itself answers that it does not exist.
/// </summary>
internal sealed class DigitalOceanLifecycleOperations
{
    /// <summary>
    /// Structured logger; it receives only service ids.
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>
    /// Initializes the operations.
    /// </summary>
    /// <param name="logger">Structured logger.</param>
    public DigitalOceanLifecycleOperations(ILogger logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Creates a droplet, or finds the one an earlier attempt created.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="context">The create.</param>
    /// <param name="region">The region setting of the plugin, or <see langword="null"/> when it is not set.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The droplet, or a refusal. The requested root password goes to the droplet in its first boot configuration, so
    /// the answer never holds a generated one.
    /// </returns>
    public async Task<ValueResult<VirtualServerInstance, PanelRefusalReason>> CreateAsync(
        IDigitalOceanApi api,
        VirtualServerCreateContext context,
        string? region,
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

        if (region is null || !DigitalOceanSlugs.IsValid(region))
        {
            return Refused(PanelRefusalReason.Other);
        }

        if (context.SshPublicKey is { } key && !DigitalOceanUserData.IsValidKey(key))
        {
            return Refused(PanelRefusalReason.Other);
        }

        var existing = await api.FindDropletAsync(context.Name, context.Service.ServiceId, ct);
        if (existing.Failure is not { } lookup)
        {
            return EarlierAttempt(existing.Value);
        }

        if (lookup != DigitalOceanFailure.NotFound)
        {
            return Refused(DigitalOceanErrors.ToRefusal(lookup));
        }

        var plan = await api.FindPlanAsync(context.Plan.Name, ct);
        if (plan.Failure is { } planFailure)
        {
            return planFailure == DigitalOceanFailure.NotFound
                ? Refused(PanelRefusalReason.PackageUnknown)
                : Refused(DigitalOceanErrors.ToRefusal(planFailure));
        }

        var image = await api.FindImageAsync(context.ImageId, ct);
        if (image.Failure is { } imageFailure)
        {
            return imageFailure == DigitalOceanFailure.NotFound
                ? Refused(PanelRefusalReason.ImageUnknown)
                : Refused(DigitalOceanErrors.ToRefusal(imageFailure));
        }

        var order = new DigitalOceanNewDroplet(
            context.Name,
            region,
            context.Plan.Name,
            context.ImageId,
            context.Service.ServiceId,
            DigitalOceanUserData.Build(context.RootPassword, context.SshPublicKey));
        var created = await api.CreateDropletAsync(order, ct);
        if (created.Failure is { } failure)
        {
            return Refused(DigitalOceanErrors.ToRefusal(failure));
        }

        _logger.LogInformation("DigitalOcean droplet created for service {ServiceId}.", context.Service.ServiceId);
        var droplet = created.Value;
        return ValueResult<VirtualServerInstance, PanelRefusalReason>.Done(
            new VirtualServerInstance(droplet.Reference, droplet.Ipv4Address, droplet.Ipv6Address, null));
    }

    /// <summary>
    /// Deletes a droplet for good.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="service">The service and its droplet.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>Succeeded</c> when the droplet was deleted now, <c>AlreadyApplied</c> when the platform holds no such droplet
    /// (or the host never got a reference), <c>Refused</c> when the platform refused and the droplet is still there.
    /// </returns>
    public async Task<PanelActionResult> TerminateAsync(
        IDigitalOceanApi api,
        PanelService service,
        CancellationToken ct)
    {
        if (!DigitalOceanReferences.TryParse(service.ProvisioningRef, out var id))
        {
            return PanelActionResult.AlreadyDone();
        }

        var deleted = await api.DeleteDropletAsync(id, ct);
        if (deleted.Failure is { } failure)
        {
            return failure == DigitalOceanFailure.NotFound
                ? PanelActionResult.AlreadyDone()
                : PanelActionResult.Refused(DigitalOceanErrors.ToRefusal(failure));
        }

        _logger.LogInformation("DigitalOcean droplet of service {ServiceId} deleted.", service.ServiceId);
        return PanelActionResult.Done();
    }

    /// <summary>
    /// Reinstalls a droplet from an image, erasing its disk. DigitalOcean cannot be told the root password of a rebuilt
    /// droplet, so the password the host sent is not used and the answer carries no generated one.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="context">The droplet and the image.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>An answer without a password, or a refusal.</returns>
    public async Task<ValueResult<VirtualServerRootPassword, PanelRefusalReason>> RebuildAsync(
        IDigitalOceanApi api,
        VirtualServerRebuildContext context,
        CancellationToken ct)
    {
        var loaded = await DigitalOceanDropletAccess.LoadAsync(api, context.Service, ct);
        if (loaded.Failure is { } missing)
        {
            return DigitalOceanDropletAccess.ValueFor<VirtualServerRootPassword>(missing);
        }

        var droplet = loaded.Value;
        if (droplet.IsSuspended)
        {
            return DigitalOceanDropletAccess.Suspended<VirtualServerRootPassword>();
        }

        DigitalOceanDropletAccess.RequireSettled(droplet);
        if (!DigitalOceanSlugs.IsValid(context.ImageId))
        {
            return ValueResult<VirtualServerRootPassword, PanelRefusalReason>.Refused(PanelRefusalReason.ImageUnknown);
        }

        var image = await api.FindImageAsync(context.ImageId, ct);
        if (image.Failure is { } imageFailure)
        {
            return imageFailure == DigitalOceanFailure.NotFound
                ? ValueResult<VirtualServerRootPassword, PanelRefusalReason>.Refused(PanelRefusalReason.ImageUnknown)
                : DigitalOceanDropletAccess.ValueFor<VirtualServerRootPassword>(imageFailure);
        }

        var rebuilt = await api.RebuildAsync(droplet.Id, context.ImageId, ct);
        if (rebuilt.Failure is { } failure)
        {
            return DigitalOceanDropletAccess.ValueFor<VirtualServerRootPassword>(failure);
        }

        _logger.LogInformation("DigitalOcean droplet of service {ServiceId} rebuilt.", context.Service.ServiceId);
        return ValueResult<VirtualServerRootPassword, PanelRefusalReason>.Done(new VirtualServerRootPassword(null));
    }

    /// <summary>
    /// Moves a droplet to another size. The droplet is powered off, resized with its disk grown to the size of the new
    /// plan, and powered on again if it was running, so it ends as it began; a plan with a smaller disk than the
    /// droplet has now is refused, because the platform cannot shrink a disk that was grown.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="context">The droplet and the plan.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>AlreadyApplied</c> for a droplet already on the plan, <c>PackageUnknown</c> for a plan that cannot be
    /// ordered, otherwise the outcome of the move.
    /// </returns>
    public async Task<PanelActionResult> ChangePlanAsync(
        IDigitalOceanApi api,
        PanelChangePackageContext context,
        CancellationToken ct)
    {
        var loaded = await DigitalOceanDropletAccess.LoadAsync(api, context.Service, ct);
        if (loaded.Failure is { } missing)
        {
            return DigitalOceanDropletAccess.ActionFor(missing);
        }

        var droplet = loaded.Value;
        if (droplet.IsSuspended)
        {
            return PanelActionResult.Refused(PanelRefusalReason.AccessDenied);
        }

        if (droplet.SizeSlug == context.Package.Name)
        {
            return PanelActionResult.AlreadyDone();
        }

        if (!DigitalOceanSlugs.IsValid(context.Package.Name))
        {
            return PanelActionResult.Refused(PanelRefusalReason.PackageUnknown);
        }

        var plan = await api.FindPlanAsync(context.Package.Name, ct);
        if (plan.Failure is { } planFailure)
        {
            return planFailure == DigitalOceanFailure.NotFound
                ? PanelActionResult.Refused(PanelRefusalReason.PackageUnknown)
                : DigitalOceanDropletAccess.ActionFor(planFailure);
        }

        if (plan.Value.DiskBytes is { } targetDisk && droplet.DiskBytes is { } currentDisk && targetDisk < currentDisk)
        {
            return PanelActionResult.Refused(PanelRefusalReason.Other);
        }

        DigitalOceanDropletAccess.RequireSettled(droplet);
        var wasRunning = droplet.Status == DigitalOceanDropletStatus.Active;
        if (wasRunning)
        {
            var stopped = await api.PowerOffAsync(droplet.Id, ct);
            if (stopped.Failure is { } notStopped)
            {
                return DigitalOceanDropletAccess.ActionFor(notStopped);
            }
        }

        var moved = await api.ResizeAsync(droplet.Id, context.Package.Name, ct);
        if (moved.Failure is { } notMoved)
        {
            return DigitalOceanDropletAccess.ActionFor(notMoved);
        }

        if (wasRunning)
        {
            var started = await api.PowerOnAsync(droplet.Id, ct);
            if (started.Failure is { } notStarted)
            {
                return DigitalOceanDropletAccess.ActionFor(notStarted);
            }
        }

        _logger.LogInformation(
            "DigitalOcean droplet of service {ServiceId} moved to another plan.",
            context.Service.ServiceId);
        return PanelActionResult.Done();
    }

    /// <summary>
    /// Resets the root password of a running droplet. DigitalOcean cannot set a chosen password and does not answer the
    /// one it generates: it mails the new password to the owner of the account. The password the host sent is not used
    /// and the answer carries no generated one.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="context">The droplet.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// An answer without a password, <c>AccessDenied</c> for a suspended droplet, <c>Other</c> for a droplet that is
    /// off, or the platform's refusal.
    /// </returns>
    public async Task<ValueResult<VirtualServerRootPassword, PanelRefusalReason>> ResetRootPasswordAsync(
        IDigitalOceanApi api,
        PanelChangePasswordContext context,
        CancellationToken ct)
    {
        var loaded = await DigitalOceanDropletAccess.LoadAsync(api, context.Service, ct);
        if (loaded.Failure is { } missing)
        {
            return DigitalOceanDropletAccess.ValueFor<VirtualServerRootPassword>(missing);
        }

        var droplet = loaded.Value;
        if (droplet.IsSuspended)
        {
            return DigitalOceanDropletAccess.Suspended<VirtualServerRootPassword>();
        }

        DigitalOceanDropletAccess.RequireSettled(droplet);
        if (droplet.Status == DigitalOceanDropletStatus.Off)
        {
            return ValueResult<VirtualServerRootPassword, PanelRefusalReason>.Refused(PanelRefusalReason.Other);
        }

        var reset = await api.ResetPasswordAsync(droplet.Id, ct);
        if (reset.Failure is { } failure)
        {
            return DigitalOceanDropletAccess.ValueFor<VirtualServerRootPassword>(failure);
        }

        _logger.LogInformation("DigitalOcean root password of service {ServiceId} reset.", context.Service.ServiceId);
        return ValueResult<VirtualServerRootPassword, PanelRefusalReason>.Done(new VirtualServerRootPassword(null));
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
    /// Answers a create that found the droplet its own service tagged under the name.
    /// </summary>
    /// <param name="droplet">The droplet that holds the name.</param>
    /// <returns>
    /// <c>AlreadyApplied</c> with the droplet's reference and the addresses the platform knows so far.
    /// </returns>
    private static ValueResult<VirtualServerInstance, PanelRefusalReason> EarlierAttempt(DigitalOceanDroplet droplet)
    {
        return ValueResult<VirtualServerInstance, PanelRefusalReason>.AlreadyDone(
            new VirtualServerInstance(droplet.Reference, droplet.Ipv4Address, droplet.Ipv6Address, null));
    }
}
