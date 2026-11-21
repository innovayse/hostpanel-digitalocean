using System.Globalization;
using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Enums;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Tests.Application;

/// <summary>
/// The snapshots of a droplet: what is listed, how a snapshot and a restore that take minutes are answered as pending
/// and finished by a repeat of the same call, and that nothing is taken, returned to or deleted twice or for another
/// droplet.
/// </summary>
public sealed class DigitalOceanSnapshotTests
{
    /// <summary>
    /// The key the plugin keeps the action of a snapshot of the sample service under.
    /// </summary>
    private const string SnapshotKey = "pending:snapshot:42";

    /// <summary>
    /// The key the plugin keeps the action of a restore of the sample service under.
    /// </summary>
    private const string RestoreKey = "pending:restore:42";

    /// <summary>
    /// Gets the harness the test runs on.
    /// </summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>
    /// Builds the request to take a snapshot of a droplet.
    /// </summary>
    /// <param name="droplet">The droplet.</param>
    /// <param name="name">The name of the snapshot.</param>
    /// <returns>The context.</returns>
    private static VirtualServerRestorePointCreateContext Take(FakeDroplet droplet, string name)
    {
        var context = ProviderHarness.On(droplet);
        return new VirtualServerRestorePointCreateContext(context.Server, context.Service, name);
    }

    /// <summary>
    /// Builds the request that acts on one snapshot of a droplet.
    /// </summary>
    /// <param name="droplet">The droplet.</param>
    /// <param name="snapshotId">The id of the snapshot as the host sends it.</param>
    /// <returns>The context.</returns>
    private static VirtualServerRestorePointContext Point(FakeDroplet droplet, string snapshotId)
    {
        var context = ProviderHarness.On(droplet);
        return new VirtualServerRestorePointContext(context.Server, context.Service, snapshotId);
    }

    /// <summary>
    /// Adds a snapshot to a droplet.
    /// </summary>
    /// <param name="droplet">The droplet.</param>
    /// <param name="id">The id of the snapshot.</param>
    /// <param name="name">The name of the snapshot.</param>
    /// <param name="type">The kind of image, <c>snapshot</c> or <c>backup</c>.</param>
    private static void AddImage(FakeDroplet droplet, long id, string name, string type = "snapshot")
    {
        droplet.Snapshots.Add(new FakeSnapshot { Id = id, Name = name, Type = type });
    }

    /// <summary>
    /// Counts the posted actions of one type on a droplet.
    /// </summary>
    /// <param name="droplet">The droplet.</param>
    /// <param name="type">The action type.</param>
    /// <returns>How many were posted.</returns>
    private int Posted(FakeDroplet droplet, string type)
    {
        return Harness.Cloud.ActionTypesPosted(droplet.Id).Count(posted => posted == type);
    }

    /// <summary>
    /// The listing holds the snapshots with their id, name, time and size, and leaves the automatic backups out.
    /// </summary>
    [Fact]
    public async Task List_HoldsTheSnapshotsAndNoBackups()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        AddImage(droplet, 11, "before-upgrade");
        AddImage(droplet, 12, "weekly", "backup");

        var result = await Harness.Provider.ListSnapshotsAsync(ProviderHarness.On(droplet), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.NotNull(result.Value);
        var point = Assert.Single(result.Value);
        Assert.Equal("11", point.Id);
        Assert.Equal("before-upgrade", point.Name);
        Assert.Equal(new DateTimeOffset(2026, 11, 10, 8, 0, 0, TimeSpan.Zero), point.CreatedAt);
        Assert.Equal(2_684_354_560L, point.SizeBytes);
    }

    /// <summary>
    /// A droplet without snapshots lists none, and the listing passes the contract check of the SDK.
    /// </summary>
    [Fact]
    public async Task List_DropletWithoutSnapshots_IsEmptyAndWellFormed()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");

        var points = await VirtualServerContract.AssertSnapshotsAreWellFormedAsync(
            Harness.Provider,
            ProviderHarness.On(droplet),
            CancellationToken.None);

        Assert.Empty(points);
    }

    /// <summary>
    /// A listing of many snapshots is followed page by page, and a well formed list has no entry twice.
    /// </summary>
    [Fact]
    public async Task List_ManySnapshots_ReturnsEveryOneOnce()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        for (var index = 1; index <= 250; index++)
        {
            AddImage(droplet, index, $"snap-{index.ToString(CultureInfo.InvariantCulture)}");
        }

        var points = await VirtualServerContract.AssertSnapshotsAreWellFormedAsync(
            Harness.Provider,
            ProviderHarness.On(droplet),
            CancellationToken.None);

        Assert.Equal(250, points.Count);
    }

    /// <summary>
    /// A droplet the platform does not hold has no snapshots to list.
    /// </summary>
    [Fact]
    public async Task List_UnknownDroplet_IsNotFound()
    {
        var result = await Harness.Provider.ListSnapshotsAsync(ProviderHarness.OnUnknown(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
    }

    /// <summary>
    /// A new snapshot is started with its name and answered as pending at once, and the action is kept in the store.
    /// </summary>
    [Fact]
    public async Task Create_NewName_StartsOneActionAndAnswersPending()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");

        var result = await Harness.Provider.CreateSnapshotAsync(Take(droplet, "nightly"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Pending, result.Outcome);
        Assert.Equal(["snapshot"], Harness.Cloud.ActionTypesPosted(droplet.Id));
        var post = Harness.Cloud.Requests.Single(request => request.Method == HttpMethod.Post);
        Assert.Equal("""{"type":"snapshot","name":"nightly"}""", post.Body);
        Assert.StartsWith("7000:", await Harness.Store.GetAsync(SnapshotKey, CancellationToken.None));
        Assert.Empty(droplet.Snapshots);
    }

    /// <summary>
    /// A repeat while the action still runs reads the stored action and starts no second one.
    /// </summary>
    [Fact]
    public async Task Create_RepeatedWhileRunning_SendsOneAction()
    {
        Harness.Cloud.ActionPolls = 10;
        var droplet = Harness.Cloud.AddDroplet("web-0142");

        for (var call = 0; call < 4; call++)
        {
            var result = await Harness.Provider.CreateSnapshotAsync(Take(droplet, "nightly"), CancellationToken.None);
            Assert.Equal(PanelOperationOutcome.Pending, result.Outcome);
        }

        Assert.Equal(1, Posted(droplet, "snapshot"));
    }

    /// <summary>
    /// The call is pending until the snapshot is listed and then already applied, and the stored action is forgotten.
    /// </summary>
    [Fact]
    public async Task Create_Repeated_PassesTheContractAndTakesOneSnapshot()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");

        var first = await VirtualServerContract.AssertCreateSnapshotIsIdempotentAsync(
            Harness.Provider,
            Take(droplet, "nightly"),
            3,
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Pending, first.Outcome);
        Assert.Equal(1, Posted(droplet, "snapshot"));
        Assert.Equal("nightly", Assert.Single(droplet.Snapshots).Name);
        Assert.Null(await Harness.Store.GetAsync(SnapshotKey, CancellationToken.None));
    }

    /// <summary>
    /// An action that ended while the list does not show the snapshot is pending once, and no second snapshot is
    /// started. When the list is read again and still lacks the snapshot, the request is answered as already applied
    /// and the key is cleared, so it is not pending for ever.
    /// </summary>
    [Fact]
    public async Task Create_ActionEndedButSnapshotNeverListed_IsPendingOnceThenAlreadyApplied()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        await Harness.Provider.CreateSnapshotAsync(Take(droplet, "nightly"), CancellationToken.None);
        var emptyList = new Dictionary<string, object?> { ["snapshots"] = new List<object>() };
        Harness.Cloud.Override = request => request.Path.EndsWith("/snapshots", StringComparison.Ordinal)
            ? FakeDigitalOcean.Json(HttpStatusCode.OK, emptyList)
            : null;

        var second = await Harness.Provider.CreateSnapshotAsync(Take(droplet, "nightly"), CancellationToken.None);
        var third = await Harness.Provider.CreateSnapshotAsync(Take(droplet, "nightly"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Pending, second.Outcome);
        Assert.Equal(PanelOperationOutcome.AlreadyApplied, third.Outcome);
        Assert.Equal(1, Posted(droplet, "snapshot"));
        Assert.Null(await Harness.Store.GetAsync(SnapshotKey, CancellationToken.None));
    }

    /// <summary>
    /// A snapshot of that name that the droplet already holds is answered as already applied and nothing is started.
    /// </summary>
    [Fact]
    public async Task Create_SnapshotOfTheNameExists_IsAlreadyApplied()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        AddImage(droplet, 11, "nightly");

        var result = await Harness.Provider.CreateSnapshotAsync(Take(droplet, "nightly"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Empty(Harness.Cloud.ActionTypesPosted(droplet.Id));
    }

    /// <summary>
    /// An action that ended in an error is forgotten and the snapshot is started again.
    /// </summary>
    [Fact]
    public async Task Create_ErroredAction_StartsAnotherOne()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        Harness.Cloud.ActionsFail = true;
        await Harness.Provider.CreateSnapshotAsync(Take(droplet, "nightly"), CancellationToken.None);
        Harness.Cloud.ActionsFail = false;

        var result = await Harness.Provider.CreateSnapshotAsync(Take(droplet, "nightly"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Pending, result.Outcome);
        Assert.Equal(2, Posted(droplet, "snapshot"));
        Assert.StartsWith("7001:", await Harness.Store.GetAsync(SnapshotKey, CancellationToken.None));
    }

    /// <summary>
    /// A name that is empty or holds a control character is refused before any request is sent.
    /// </summary>
    /// <param name="name">The name that cannot be used.</param>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("line\nbreak")]
    public async Task Create_UnusableName_IsRefusedWithoutARequest(string name)
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");

        var result = await Harness.Provider.CreateSnapshotAsync(Take(droplet, name), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.Empty(Harness.Cloud.Requests);
    }

    /// <summary>
    /// A suspended service takes no snapshot.
    /// </summary>
    [Fact]
    public async Task Create_SuspendedService_IsRefusedWithAccessDenied()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        await Harness.State.SetSuspendedAsync(ProviderHarness.ServiceId, true, CancellationToken.None);

        var result = await Harness.Provider.CreateSnapshotAsync(Take(droplet, "nightly"), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
        Assert.Empty(Harness.Cloud.ActionTypesPosted(droplet.Id));
    }

    /// <summary>
    /// A droplet the platform does not hold is not found.
    /// </summary>
    [Fact]
    public async Task Create_UnknownDroplet_IsNotFound()
    {
        var context = ProviderHarness.OnUnknown();

        var result = await Harness.Provider.CreateSnapshotAsync(
            new VirtualServerRestorePointCreateContext(context.Server, context.Service, "nightly"),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
    }

    /// <summary>
    /// A droplet held by another change makes the call throw, so the host retries, and nothing is started.
    /// </summary>
    [Fact]
    public async Task Create_LockedDroplet_Throws()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        droplet.Locked = true;

        var exception = await Assert.ThrowsAsync<DigitalOceanApiException>(
            () => Harness.Provider.CreateSnapshotAsync(Take(droplet, "nightly"), CancellationToken.None));

        Assert.Equal(DigitalOceanApiFailureKind.Busy, exception.Kind);
        Assert.Empty(Harness.Cloud.ActionTypesPosted(droplet.Id));
    }

    /// <summary>
    /// A restore rebuilds the droplet from the snapshot, answers pending at once and keeps the action.
    /// </summary>
    [Fact]
    public async Task Restore_ListedSnapshot_StartsOneRebuildAndAnswersPending()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        AddImage(droplet, 11, "before-upgrade");

        var result = await Harness.Provider.RestoreSnapshotAsync(Point(droplet, "11"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Pending, result.Outcome);
        var post = Harness.Cloud.Requests.Single(request => request.Method == HttpMethod.Post);
        Assert.Equal("""{"type":"rebuild","image":11}""", post.Body);
        Assert.Equal(11, droplet.RebuiltFrom);
        Assert.StartsWith("7000:", await Harness.Store.GetAsync(RestoreKey, CancellationToken.None));
    }

    /// <summary>
    /// A repeat while the rebuild runs starts no second destructive rebuild, and the call succeeds once it ended.
    /// </summary>
    [Fact]
    public async Task Restore_Repeated_SendsOneRebuildAndSucceedsWhenItEnded()
    {
        Harness.Cloud.ActionPolls = 2;
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        AddImage(droplet, 11, "before-upgrade");

        var first = await Harness.Provider.RestoreSnapshotAsync(Point(droplet, "11"), CancellationToken.None);
        var second = await Harness.Provider.RestoreSnapshotAsync(Point(droplet, "11"), CancellationToken.None);
        var third = await Harness.Provider.RestoreSnapshotAsync(Point(droplet, "11"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Pending, first.Outcome);
        Assert.Equal(PanelOperationOutcome.Pending, second.Outcome);
        Assert.Equal(PanelOperationOutcome.Succeeded, third.Outcome);
        Assert.Equal(1, Posted(droplet, "rebuild"));
        Assert.Null(await Harness.Store.GetAsync(RestoreKey, CancellationToken.None));
    }

    /// <summary>
    /// A rebuild whose answer never arrived is found in the actions of the droplet by the repeat, which sends no second
    /// rebuild and finishes the restore once the action that was started ended.
    /// </summary>
    [Fact]
    public async Task Restore_AnswerLost_RepeatSendsNoSecondRebuild()
    {
        Harness.Cloud.ActionPolls = 2;
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        AddImage(droplet, 11, "before-upgrade");
        Harness.Cloud.LosesAnswerTo = request => request.Method == HttpMethod.Post;
        await Assert.ThrowsAnyAsync<Exception>(
            () => Harness.Provider.RestoreSnapshotAsync(Point(droplet, "11"), CancellationToken.None));
        Harness.Cloud.LosesAnswerTo = null;
        Assert.StartsWith("0:", await Harness.Store.GetAsync(RestoreKey, CancellationToken.None));

        var second = await Harness.Provider.RestoreSnapshotAsync(Point(droplet, "11"), CancellationToken.None);
        var third = await Harness.Provider.RestoreSnapshotAsync(Point(droplet, "11"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Pending, second.Outcome);
        Assert.Equal(PanelOperationOutcome.Succeeded, third.Outcome);
        Assert.Equal(1, Posted(droplet, "rebuild"));
        Assert.Null(await Harness.Store.GetAsync(RestoreKey, CancellationToken.None));
    }

    /// <summary>
    /// A rebuild request that did not reach the platform leaves only the intent behind, and the repeat finds no rebuild
    /// in the actions of the droplet and sends it.
    /// </summary>
    [Fact]
    public async Task Restore_RequestNeverReachedThePlatform_RepeatSendsTheRebuild()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        AddImage(droplet, 11, "before-upgrade");
        await Harness.State.SetPendingAsync(
            ProviderHarness.ServiceId,
            DigitalOceanPendingKind.Restore,
            DigitalOceanPendingAction.Intent("11", ProviderHarness.Now),
            CancellationToken.None);

        var result = await Harness.Provider.RestoreSnapshotAsync(Point(droplet, "11"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Pending, result.Outcome);
        Assert.Equal(1, Posted(droplet, "rebuild"));
        Assert.StartsWith("7000:", await Harness.Store.GetAsync(RestoreKey, CancellationToken.None));
    }

    /// <summary>
    /// A rebuild that ended in an error is forgotten and sent again.
    /// </summary>
    [Fact]
    public async Task Restore_ErroredAction_StartsAnotherRebuild()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        AddImage(droplet, 11, "before-upgrade");
        Harness.Cloud.ActionsFail = true;
        await Harness.Provider.RestoreSnapshotAsync(Point(droplet, "11"), CancellationToken.None);
        Harness.Cloud.ActionsFail = false;

        var result = await Harness.Provider.RestoreSnapshotAsync(Point(droplet, "11"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Pending, result.Outcome);
        Assert.Equal(2, Posted(droplet, "rebuild"));
    }

    /// <summary>
    /// An id that the droplet's list does not show, one of another droplet's snapshot, a backup and text that is not
    /// an id are all not found, and no rebuild is sent.
    /// </summary>
    /// <param name="snapshotId">The id the host sends.</param>
    [Theory]
    [InlineData("99")]
    [InlineData("21")]
    [InlineData("12")]
    [InlineData("abc")]
    [InlineData("")]
    public async Task Restore_SnapshotTheDropletDoesNotHold_IsNotFoundAndNothingIsSent(string snapshotId)
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        AddImage(droplet, 11, "before-upgrade");
        AddImage(droplet, 12, "weekly", "backup");
        var other = Harness.Cloud.AddDroplet("web-0143", "active", 43);
        AddImage(other, 21, "foreign");

        var result = await Harness.Provider.RestoreSnapshotAsync(Point(droplet, snapshotId), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
        Assert.Empty(Harness.Cloud.ActionTypesPosted(droplet.Id));
        Assert.Null(droplet.RebuiltFrom);
    }

    /// <summary>
    /// A suspended service is not returned to a snapshot.
    /// </summary>
    [Fact]
    public async Task Restore_SuspendedService_IsRefusedWithAccessDenied()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        AddImage(droplet, 11, "before-upgrade");
        await Harness.State.SetSuspendedAsync(ProviderHarness.ServiceId, true, CancellationToken.None);

        var result = await Harness.Provider.RestoreSnapshotAsync(Point(droplet, "11"), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
        Assert.Empty(Harness.Cloud.ActionTypesPosted(droplet.Id));
    }

    /// <summary>
    /// A droplet the platform does not hold is not found for a restore.
    /// </summary>
    [Fact]
    public async Task Restore_UnknownDroplet_IsNotFound()
    {
        var context = ProviderHarness.OnUnknown();

        var result = await Harness.Provider.RestoreSnapshotAsync(
            new VirtualServerRestorePointContext(context.Server, context.Service, "11"),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
    }

    /// <summary>
    /// A delete removes the snapshot, and a repeat answers already applied without another call.
    /// </summary>
    [Fact]
    public async Task Delete_Repeated_DeletesOnceAndPassesTheContract()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        AddImage(droplet, 11, "before-upgrade");

        var first = await VirtualServerContract.AssertDeleteSnapshotIsIdempotentAsync(
            Harness.Provider,
            Point(droplet, "11"),
            3,
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.Empty(droplet.Snapshots);
        Assert.Equal(1, Harness.Cloud.Count(HttpMethod.Delete, "snapshots/11"));
    }

    /// <summary>
    /// A snapshot of another droplet, a backup and text that is not an id are never deleted: the call is already
    /// applied and no delete is sent.
    /// </summary>
    /// <param name="snapshotId">The id the host sends.</param>
    [Theory]
    [InlineData("21")]
    [InlineData("12")]
    [InlineData("abc")]
    [InlineData("99")]
    public async Task Delete_ImageThatIsNotASnapshotOfTheDroplet_IsAlreadyAppliedAndNothingIsDeleted(
        string snapshotId)
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        AddImage(droplet, 12, "weekly", "backup");
        var other = Harness.Cloud.AddDroplet("web-0143", "active", 43);
        AddImage(other, 21, "foreign");

        var result = await Harness.Provider.DeleteSnapshotAsync(Point(droplet, snapshotId), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal(0, Harness.Cloud.Requests.Count(request => request.Method == HttpMethod.Delete));
        Assert.Single(other.Snapshots);
        Assert.Single(droplet.Snapshots);
    }

    /// <summary>
    /// A droplet the platform does not hold is not found for a delete.
    /// </summary>
    [Fact]
    public async Task Delete_UnknownDroplet_IsNotFound()
    {
        var context = ProviderHarness.OnUnknown();

        var result = await Harness.Provider.DeleteSnapshotAsync(
            new VirtualServerRestorePointContext(context.Server, context.Service, "11"),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
    }

    /// <summary>
    /// A snapshot that vanished between the list and the delete is already gone.
    /// </summary>
    [Fact]
    public async Task Delete_SnapshotGoneAtTheDelete_IsAlreadyApplied()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        AddImage(droplet, 11, "before-upgrade");
        Harness.Cloud.Override = request => request.Method == HttpMethod.Delete
            ? FakeDigitalOcean.Error(HttpStatusCode.NotFound, "not_found")
            : null;

        var result = await Harness.Provider.DeleteSnapshotAsync(Point(droplet, "11"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
    }

    /// <summary>
    /// A token that may not manage snapshots is a refusal, not an exception.
    /// </summary>
    [Fact]
    public async Task Delete_TokenMayNotDelete_IsRefusedWithAccessDenied()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        AddImage(droplet, 11, "before-upgrade");
        Harness.Cloud.Override = request => request.Method == HttpMethod.Delete
            ? FakeDigitalOcean.Error(HttpStatusCode.Forbidden, "forbidden")
            : null;

        var result = await Harness.Provider.DeleteSnapshotAsync(Point(droplet, "11"), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
        Assert.Single(droplet.Snapshots);
    }

    /// <summary>
    /// A terminate forgets the actions of a snapshot and a restore of the service.
    /// </summary>
    [Fact]
    public async Task Terminate_ForgetsThePendingActions()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        AddImage(droplet, 11, "before-upgrade");
        Harness.Cloud.ActionPolls = 10;
        await Harness.Provider.CreateSnapshotAsync(Take(droplet, "nightly"), CancellationToken.None);
        await Harness.Provider.RestoreSnapshotAsync(Point(droplet, "11"), CancellationToken.None);
        Assert.NotNull(await Harness.Store.GetAsync(SnapshotKey, CancellationToken.None));
        Assert.NotNull(await Harness.Store.GetAsync(RestoreKey, CancellationToken.None));

        var service = ProviderHarness.Service(droplet.Id.ToString(CultureInfo.InvariantCulture));
        await Harness.Provider.TerminateServerAsync(
            new PanelTerminateContext(ProviderHarness.Server(), service, "cancelled"),
            CancellationToken.None);

        Assert.Null(await Harness.Store.GetAsync(SnapshotKey, CancellationToken.None));
        Assert.Null(await Harness.Store.GetAsync(RestoreKey, CancellationToken.None));
    }
}
