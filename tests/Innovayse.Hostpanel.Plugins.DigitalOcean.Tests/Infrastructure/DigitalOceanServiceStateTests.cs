using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Enums;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Configuration;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Tests.Infrastructure;

/// <summary>
/// The state of the services in the plugin store: one mark per service and kind, present only while it holds.
/// </summary>
public sealed class DigitalOceanServiceStateTests
{
    /// <summary>
    /// Gets the store the state is kept in.
    /// </summary>
    private InMemoryPluginStore Store { get; } = new();

    /// <summary>
    /// Gets the state under test.
    /// </summary>
    private DigitalOceanServiceState State => new(Store);

    /// <summary>
    /// A service that was never marked is neither suspended nor waiting to be powered on.
    /// </summary>
    [Fact]
    public async Task NewService_HasNoMarks()
    {
        Assert.False(await State.IsSuspendedAsync(42, CancellationToken.None));
        Assert.False(await State.IsAwaitingPowerOnAsync(42, CancellationToken.None));
    }

    /// <summary>
    /// A suspension is kept for its own service only, and clearing it removes the key.
    /// </summary>
    [Fact]
    public async Task Suspended_IsKeptPerServiceAndClearedByRemovingTheKey()
    {
        await State.SetSuspendedAsync(42, true, CancellationToken.None);

        Assert.True(await State.IsSuspendedAsync(42, CancellationToken.None));
        Assert.False(await State.IsSuspendedAsync(43, CancellationToken.None));
        Assert.False(await State.IsAwaitingPowerOnAsync(42, CancellationToken.None));
        Assert.NotNull(await Store.GetAsync("suspended:42", CancellationToken.None));

        await State.SetSuspendedAsync(42, false, CancellationToken.None);

        Assert.False(await State.IsSuspendedAsync(42, CancellationToken.None));
        Assert.Null(await Store.GetAsync("suspended:42", CancellationToken.None));
    }

    /// <summary>
    /// The mark of a plan change in progress is kept apart from the suspension.
    /// </summary>
    [Fact]
    public async Task AwaitingPowerOn_IsKeptApartFromTheSuspension()
    {
        await State.SetAwaitingPowerOnAsync(42, true, CancellationToken.None);

        Assert.True(await State.IsAwaitingPowerOnAsync(42, CancellationToken.None));
        Assert.False(await State.IsSuspendedAsync(42, CancellationToken.None));
        Assert.NotNull(await Store.GetAsync("was-running:42", CancellationToken.None));

        await State.SetAwaitingPowerOnAsync(42, false, CancellationToken.None);

        Assert.False(await State.IsAwaitingPowerOnAsync(42, CancellationToken.None));
    }

    /// <summary>
    /// Setting a mark twice and clearing one that is not set are both harmless.
    /// </summary>
    [Fact]
    public async Task Marks_RepeatedOrClearedWhenUnset_AreHarmless()
    {
        await State.SetSuspendedAsync(42, true, CancellationToken.None);
        await State.SetSuspendedAsync(42, true, CancellationToken.None);
        await State.SetAwaitingPowerOnAsync(42, false, CancellationToken.None);

        Assert.True(await State.IsSuspendedAsync(42, CancellationToken.None));
        Assert.False(await State.IsAwaitingPowerOnAsync(42, CancellationToken.None));
    }

    /// <summary>
    /// Clearing a service removes both of its keys and leaves the other services alone.
    /// </summary>
    [Fact]
    public async Task Clear_RemovesEveryKeyOfTheServiceOnly()
    {
        await State.SetSuspendedAsync(42, true, CancellationToken.None);
        await State.SetAwaitingPowerOnAsync(42, true, CancellationToken.None);
        await State.SetSuspendedAsync(43, true, CancellationToken.None);

        await State.ClearAsync(42, CancellationToken.None);

        Assert.Null(await Store.GetAsync("suspended:42", CancellationToken.None));
        Assert.Null(await Store.GetAsync("was-running:42", CancellationToken.None));
        Assert.True(await State.IsSuspendedAsync(43, CancellationToken.None));
    }

    /// <summary>
    /// Every key the plugin writes is one the host's store accepts.
    /// </summary>
    [Fact]
    public void Keys_AreValidStoreKeys()
    {
        Assert.True(PluginStoreKeys.IsValidKey(DigitalOceanStoreKeys.Suspended(int.MaxValue)));
        Assert.True(PluginStoreKeys.IsValidKey(DigitalOceanStoreKeys.WasRunning(int.MaxValue)));
        foreach (var kind in Enum.GetValues<DigitalOceanPendingKind>())
        {
            Assert.True(PluginStoreKeys.IsValidKey(DigitalOceanStoreKeys.Pending(int.MaxValue, kind)));
        }
    }

    /// <summary>
    /// A service with no action stored has none pending, and the actions of the two kinds are kept apart per service.
    /// </summary>
    [Fact]
    public async Task Pending_IsKeptPerServiceAndKind()
    {
        Assert.Null(await State.GetPendingAsync(42, DigitalOceanPendingKind.Snapshot, CancellationToken.None));

        var action = DigitalOceanPendingAction.For(7001, "nightly");
        await State.SetPendingAsync(42, DigitalOceanPendingKind.Snapshot, action, CancellationToken.None);

        var stored = await State.GetPendingAsync(42, DigitalOceanPendingKind.Snapshot, CancellationToken.None);
        Assert.Equal(action, stored);
        Assert.Null(await State.GetPendingAsync(42, DigitalOceanPendingKind.Restore, CancellationToken.None));
        Assert.Null(await State.GetPendingAsync(43, DigitalOceanPendingKind.Snapshot, CancellationToken.None));
        Assert.NotNull(await Store.GetAsync("pending:snapshot:42", CancellationToken.None));

        await State.ClearPendingAsync(42, DigitalOceanPendingKind.Snapshot, CancellationToken.None);

        Assert.Null(await State.GetPendingAsync(42, DigitalOceanPendingKind.Snapshot, CancellationToken.None));
        Assert.Null(await Store.GetAsync("pending:snapshot:42", CancellationToken.None));
    }

    /// <summary>
    /// A stored value the plugin did not write is read as no action, so it can never start or end an operation.
    /// </summary>
    [Fact]
    public async Task Pending_StoredGarbage_IsReadAsNone()
    {
        await Store.SetAsync("pending:restore:42", "not-an-action", CancellationToken.None);

        Assert.Null(await State.GetPendingAsync(42, DigitalOceanPendingKind.Restore, CancellationToken.None));
    }

    /// <summary>
    /// Clearing a service also removes its pending actions and leaves the other services alone.
    /// </summary>
    [Fact]
    public async Task Clear_AlsoRemovesThePendingActionsOfTheServiceOnly()
    {
        var action = DigitalOceanPendingAction.For(7001, "nightly");
        await State.SetPendingAsync(42, DigitalOceanPendingKind.Snapshot, action, CancellationToken.None);
        await State.SetPendingAsync(42, DigitalOceanPendingKind.Restore, action, CancellationToken.None);
        await State.SetPendingAsync(43, DigitalOceanPendingKind.Snapshot, action, CancellationToken.None);

        await State.ClearAsync(42, CancellationToken.None);

        Assert.Null(await Store.GetAsync("pending:snapshot:42", CancellationToken.None));
        Assert.Null(await Store.GetAsync("pending:restore:42", CancellationToken.None));
        Assert.NotNull(await Store.GetAsync("pending:snapshot:43", CancellationToken.None));
    }
}
