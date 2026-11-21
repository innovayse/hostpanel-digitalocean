using System.Globalization;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Results;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Enums;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Application;

/// <summary>
/// The snapshots of a droplet: list, take, return to and delete. A snapshot and a restore take minutes, so the call
/// that starts one answers <c>Pending</c> at once and the host repeats the same call. The action the platform
/// accepted is kept in the plugin's own store (<see cref="IDigitalOceanServiceState"/>) together with a digest of what
/// it is for, so a repeat reads that action instead of starting another: a snapshot is therefore never taken twice
/// for one name, and a destructive rebuild is never sent twice while the first one runs. The intent to rebuild is
/// stored before the request is sent, so when the answer is lost, or the action id cannot be stored, a repeat reads the
/// recent actions of the droplet for a rebuild instead of sending another. A snapshot is found by its
/// name in the list of the droplet, because DigitalOcean keeps no snapshot name unique. Only a snapshot that the list
/// of the droplet shows is restored or deleted, so an id of another droplet's snapshot is never acted on. DigitalOcean
/// names no error for a droplet that has reached its snapshot limit, so that case is not told apart from any other
/// 422 and is thrown like it.
/// </summary>
internal sealed class DigitalOceanSnapshotOperations
{
    /// <summary>
    /// How far before the intent to rebuild a droplet the platform's clock may be, so that a rebuild the platform dates
    /// a little earlier than the plugin's clock does is still found.
    /// </summary>
    private static readonly TimeSpan ClockSkew = TimeSpan.FromMinutes(1);

    /// <summary>
    /// Where the action of a snapshot or a restore in progress is kept, and the suspension of a service.
    /// </summary>
    private readonly IDigitalOceanServiceState _state;

    /// <summary>
    /// The clock that dates the intent to rebuild a droplet.
    /// </summary>
    private readonly TimeProvider _time;

    /// <summary>
    /// Initializes the operations.
    /// </summary>
    /// <param name="time">The clock that dates the intent to rebuild a droplet.</param>
    /// <param name="state">Where the state of a service is kept.</param>
    public DigitalOceanSnapshotOperations(TimeProvider time, IDigitalOceanServiceState state)
    {
        _time = time;
        _state = state;
    }

    /// <summary>
    /// Lists the snapshots of a droplet.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="service">The service and its droplet.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The snapshots, empty for a droplet without any, or <c>NotFound</c> or a refusal.</returns>
    /// <exception cref="DigitalOceanApiException">
    /// The platform answered something that leaves the outcome unknown.
    /// </exception>
    public async Task<ValueResult<IReadOnlyList<VirtualServerRestorePoint>, PanelRefusalReason>> ListAsync(
        IDigitalOceanApi api,
        PanelService service,
        CancellationToken ct)
    {
        var loaded = await DigitalOceanDropletAccess.LoadAsync(api, service, ct);
        if (loaded.Failure is { } missing)
        {
            return DigitalOceanDropletAccess.ValueFor<IReadOnlyList<VirtualServerRestorePoint>>(missing);
        }

        var snapshots = await api.ListSnapshotsAsync(loaded.Value.Id, ct);
        if (snapshots.Failure is { } failure)
        {
            return DigitalOceanDropletAccess.ValueFor<IReadOnlyList<VirtualServerRestorePoint>>(failure);
        }

        return ValueResult<IReadOnlyList<VirtualServerRestorePoint>, PanelRefusalReason>.Done(
            snapshots.Value.Select(ToRestorePoint).ToList());
    }

    /// <summary>
    /// Takes a snapshot of a droplet, or finds the one an earlier call of the same request started.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="context">The droplet and the name of the snapshot.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>AlreadyApplied</c> when the droplet holds a snapshot of that name, <c>Pending</c> while the platform makes
    /// it, <c>Other</c> for a name that cannot be used, <c>AccessDenied</c> for a suspended service.
    /// </returns>
    /// <exception cref="DigitalOceanApiException">
    /// The droplet is busy, or the platform answered something that leaves the outcome unknown.
    /// </exception>
    public async Task<PanelActionResult> CreateAsync(
        IDigitalOceanApi api,
        VirtualServerRestorePointCreateContext context,
        CancellationToken ct)
    {
        if (!DigitalOceanSnapshotNames.IsValid(context.Name))
        {
            return PanelActionResult.Refused(PanelRefusalReason.Other);
        }

        var loaded = await DigitalOceanDropletAccess.LoadAsync(api, context.Service, ct);
        if (loaded.Failure is { } missing)
        {
            return DigitalOceanDropletAccess.ActionFor(missing);
        }

        var serviceId = context.Service.ServiceId;
        if (await _state.IsSuspendedAsync(serviceId, ct))
        {
            return PanelActionResult.Refused(PanelRefusalReason.AccessDenied);
        }

        var droplet = loaded.Value;
        var snapshots = await api.ListSnapshotsAsync(droplet.Id, ct);
        if (snapshots.Failure is { } failure)
        {
            return DigitalOceanDropletAccess.ActionFor(failure);
        }

        if (snapshots.Value.Any(snapshot => snapshot.Name == context.Name))
        {
            await _state.ClearPendingAsync(serviceId, DigitalOceanPendingKind.Snapshot, ct);
            return PanelActionResult.AlreadyDone();
        }

        var stored = await StoredActionAsync(api, serviceId, DigitalOceanPendingKind.Snapshot, context.Name, ct);
        if (stored is { State: DigitalOceanActionState.Completed } ended)
        {
            // An action that ended but whose snapshot the list does not show is pending the first time, because
            // sending another would make a second snapshot, which DigitalOcean bills. When the list is read once
            // more and still lacks it, the snapshot is gone, and the request is as done as it will get.
            if (ended.Action.Unlisted)
            {
                await _state.ClearPendingAsync(serviceId, DigitalOceanPendingKind.Snapshot, ct);
                return PanelActionResult.AlreadyDone();
            }

            await _state.SetPendingAsync(serviceId, DigitalOceanPendingKind.Snapshot, ended.Action.AsUnlisted(), ct);
            return PanelActionResult.Pending();
        }

        if (stored is not null)
        {
            return PanelActionResult.Pending();
        }

        DigitalOceanDropletAccess.RequireSettled(droplet);
        var started = await api.StartSnapshotAsync(droplet.Id, context.Name, ct);
        if (started.Failure is { } notStarted)
        {
            return DigitalOceanDropletAccess.ActionFor(notStarted);
        }

        await _state.SetPendingAsync(
            serviceId,
            DigitalOceanPendingKind.Snapshot,
            DigitalOceanPendingAction.For(started.Value.Id, context.Name),
            ct);
        return PanelActionResult.Pending();
    }

    /// <summary>
    /// Returns a droplet to a snapshot by rebuilding it from the snapshot, which replaces its disk.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="context">The droplet and the id of the snapshot.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>Pending</c> while the platform rebuilds the droplet, <c>Succeeded</c> once it did, <c>NotFound</c> for a
    /// droplet, or a snapshot of it, the platform does not hold, <c>AccessDenied</c> for a suspended service.
    /// </returns>
    /// <exception cref="DigitalOceanApiException">
    /// The droplet is busy, or the platform answered something that leaves the outcome unknown.
    /// </exception>
    public async Task<PanelActionResult> RestoreAsync(
        IDigitalOceanApi api,
        VirtualServerRestorePointContext context,
        CancellationToken ct)
    {
        var loaded = await DigitalOceanDropletAccess.LoadAsync(api, context.Service, ct);
        if (loaded.Failure is { } missing)
        {
            return DigitalOceanDropletAccess.ActionFor(missing);
        }

        var serviceId = context.Service.ServiceId;
        if (await _state.IsSuspendedAsync(serviceId, ct))
        {
            return PanelActionResult.Refused(PanelRefusalReason.AccessDenied);
        }

        var droplet = loaded.Value;
        var snapshot = await FindSnapshotAsync(api, droplet.Id, context.RestorePointId, ct);
        if (snapshot.Failure is { } failure)
        {
            return DigitalOceanDropletAccess.ActionFor(failure);
        }

        var target = snapshot.Value;
        var subject = target.Id.ToString(CultureInfo.InvariantCulture);
        if (await AdoptLostRebuildAsync(api, serviceId, droplet.Id, subject, ct) is { } unread)
        {
            return DigitalOceanDropletAccess.ActionFor(unread);
        }

        switch ((await StoredActionAsync(api, serviceId, DigitalOceanPendingKind.Restore, subject, ct))?.State)
        {
            case DigitalOceanActionState.InProgress or DigitalOceanActionState.Unknown:
                return PanelActionResult.Pending();
            case DigitalOceanActionState.Completed:
                await _state.ClearPendingAsync(serviceId, DigitalOceanPendingKind.Restore, ct);
                return PanelActionResult.Done();
        }

        DigitalOceanDropletAccess.RequireSettled(droplet);

        // The intent is stored before the request, so a request whose answer is lost, or whose action id cannot be
        // stored, is found again by the repeat instead of being sent a second time.
        await _state.SetPendingAsync(
            serviceId,
            DigitalOceanPendingKind.Restore,
            DigitalOceanPendingAction.Intent(subject, _time.GetUtcNow()),
            ct);
        var started = await api.StartRebuildAsync(droplet.Id, target.Id, ct);
        if (started.Failure is { } notStarted)
        {
            await _state.ClearPendingAsync(serviceId, DigitalOceanPendingKind.Restore, ct);
            return DigitalOceanDropletAccess.ActionFor(notStarted);
        }

        await _state.SetPendingAsync(
            serviceId,
            DigitalOceanPendingKind.Restore,
            DigitalOceanPendingAction.For(started.Value.Id, subject),
            ct);
        return PanelActionResult.Pending();
    }

    /// <summary>
    /// Deletes a snapshot of a droplet.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="context">The droplet and the id of the snapshot.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>Succeeded</c> when the snapshot was deleted now, <c>AlreadyApplied</c> when the droplet holds no such
    /// snapshot (also for an id the plugin never issued, which names nothing to delete), <c>NotFound</c> for a droplet
    /// the platform does not hold.
    /// </returns>
    /// <exception cref="DigitalOceanApiException">
    /// The platform answered something that leaves the outcome unknown.
    /// </exception>
    public async Task<PanelActionResult> DeleteAsync(
        IDigitalOceanApi api,
        VirtualServerRestorePointContext context,
        CancellationToken ct)
    {
        var loaded = await DigitalOceanDropletAccess.LoadAsync(api, context.Service, ct);
        if (loaded.Failure is { } missing)
        {
            return DigitalOceanDropletAccess.ActionFor(missing);
        }

        var snapshot = await FindSnapshotAsync(api, loaded.Value.Id, context.RestorePointId, ct);
        if (snapshot.Failure == DigitalOceanFailure.NotFound)
        {
            return PanelActionResult.AlreadyDone();
        }

        if (snapshot.Failure is { } failure)
        {
            return DigitalOceanDropletAccess.ActionFor(failure);
        }

        var deleted = await api.DeleteSnapshotAsync(snapshot.Value.Id, ct);
        return deleted.Failure == DigitalOceanFailure.NotFound
            ? PanelActionResult.AlreadyDone()
            : DigitalOceanDropletAccess.ActionFor(deleted, PanelActionResult.Done());
    }

    /// <summary>
    /// Describes a snapshot the way the host stores a restore point.
    /// </summary>
    /// <param name="snapshot">The snapshot.</param>
    /// <returns>The restore point, whose id is the decimal text of the snapshot's id.</returns>
    private static VirtualServerRestorePoint ToRestorePoint(DigitalOceanSnapshot snapshot)
    {
        return new VirtualServerRestorePoint(
            snapshot.Id.ToString(CultureInfo.InvariantCulture),
            snapshot.Name,
            snapshot.CreatedAt,
            snapshot.SizeBytes);
    }

    /// <summary>
    /// Finds the snapshot of a droplet that an id of the host names.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="dropletId">The platform's id of the droplet.</param>
    /// <param name="restorePointId">The id the host sent.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The snapshot, <c>NotFound</c> when the id is not one the plugin issued or the droplet holds no such snapshot, or
    /// the refusal of the listing.
    /// </returns>
    private static async Task<DigitalOceanResult<DigitalOceanSnapshot>> FindSnapshotAsync(
        IDigitalOceanApi api,
        long dropletId,
        string restorePointId,
        CancellationToken ct)
    {
        if (!DigitalOceanReferences.TryParse(restorePointId, out var id))
        {
            return DigitalOceanResult<DigitalOceanSnapshot>.Fail(DigitalOceanFailure.NotFound);
        }

        var snapshots = await api.ListSnapshotsAsync(dropletId, ct);
        if (snapshots.Failure is { } failure)
        {
            return DigitalOceanResult<DigitalOceanSnapshot>.Fail(failure);
        }

        return snapshots.Value.FirstOrDefault(snapshot => snapshot.Id == id) is { } found
            ? DigitalOceanResult<DigitalOceanSnapshot>.Accept(found)
            : DigitalOceanResult<DigitalOceanSnapshot>.Fail(DigitalOceanFailure.NotFound);
    }

    /// <summary>
    /// Finds the rebuild an earlier call of the same request may have started and whose answer never arrived, and
    /// stores its action, so the call goes on from it instead of sending a second destructive rebuild.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="serviceId">The host's id of the service.</param>
    /// <param name="dropletId">The platform's id of the droplet.</param>
    /// <param name="subject">The id of the snapshot to restore.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <see langword="null"/> when nothing was lost or the droplet's actions were read, or the refusal of the read.
    /// </returns>
    /// <exception cref="DigitalOceanApiException">
    /// The platform answered something that leaves the outcome unknown.
    /// </exception>
    private async Task<DigitalOceanFailure?> AdoptLostRebuildAsync(
        IDigitalOceanApi api,
        int serviceId,
        long dropletId,
        string subject,
        CancellationToken ct)
    {
        var intent = await _state.GetPendingAsync(serviceId, DigitalOceanPendingKind.Restore, ct);
        if (intent is not { HasAction: false, Since: { } since } || !intent.IsFor(subject))
        {
            return null;
        }

        var rebuilds = await api.ListRebuildsAsync(dropletId, since - ClockSkew, ct);
        if (rebuilds.Failure is { } failure)
        {
            return failure;
        }

        if (rebuilds.Value.Count > 0)
        {
            await _state.SetPendingAsync(
                serviceId,
                DigitalOceanPendingKind.Restore,
                DigitalOceanPendingAction.For(rebuilds.Value[0].Id, subject),
                ct);
        }

        return null;
    }

    /// <summary>
    /// Reads the state of the action stored for an operation, when the stored action is for the same subject and the
    /// platform has accepted it.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="serviceId">The host's id of the service.</param>
    /// <param name="kind">The kind of operation.</param>
    /// <param name="subject">
    /// What the new request is for: the name of a snapshot, or the id of the snapshot to restore.
    /// </param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The stored action and its state, or <see langword="null"/> when none is stored for the subject, when only the
    /// intent to start one is stored, or when it errored, in which case it is forgotten.
    /// </returns>
    /// <exception cref="DigitalOceanApiException">The action could not be read.</exception>
    private async Task<(DigitalOceanPendingAction Action, DigitalOceanActionState State)?> StoredActionAsync(
        IDigitalOceanApi api,
        int serviceId,
        DigitalOceanPendingKind kind,
        string subject,
        CancellationToken ct)
    {
        var pending = await _state.GetPendingAsync(serviceId, kind, ct);
        if (pending is not { HasAction: true } || !pending.IsFor(subject))
        {
            return null;
        }

        var state = await api.GetActionStateAsync(pending.ActionId, ct);
        if (state == DigitalOceanActionState.Errored)
        {
            await _state.ClearPendingAsync(serviceId, kind, ct);
            return null;
        }

        return (pending, state);
    }
}
