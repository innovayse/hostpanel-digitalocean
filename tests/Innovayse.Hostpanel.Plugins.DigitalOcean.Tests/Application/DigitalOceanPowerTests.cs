using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Tests.Application;

/// <summary>
/// Start, stop, reboot, suspend and unsuspend: the state each wants, what a repeat does, and how a suspension is kept.
/// </summary>
public sealed class DigitalOceanPowerTests
{
    /// <summary>
    /// Gets the harness the test runs on.
    /// </summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>
    /// Builds a suspend context for a droplet.
    /// </summary>
    /// <param name="droplet">The droplet.</param>
    /// <returns>The context.</returns>
    private static PanelSuspendContext Suspend(FakeDroplet droplet)
    {
        var context = ProviderHarness.On(droplet);
        return new PanelSuspendContext(context.Server, context.Service, "overdue");
    }

    /// <summary>
    /// Marks the sample service as suspended in the plugin store, as a suspension earlier did.
    /// </summary>
    /// <returns>A task that completes when the mark is written.</returns>
    private Task MarkSuspendedAsync()
    {
        return Harness.State.SetSuspendedAsync(ProviderHarness.ServiceId, true, CancellationToken.None);
    }

    /// <summary>
    /// Reads whether the sample service is suspended in the plugin store.
    /// </summary>
    /// <returns>Whether the mark is set.</returns>
    private Task<bool> IsSuspendedAsync()
    {
        return Harness.State.IsSuspendedAsync(ProviderHarness.ServiceId, CancellationToken.None);
    }

    /// <summary>
    /// Counts the requests that change something.
    /// </summary>
    /// <returns>How many requests were not reads.</returns>
    private int Changes()
    {
        return Harness.Cloud.Requests.Count(request => request.Method != HttpMethod.Get);
    }

    /// <summary>
    /// A stopped droplet is powered on and the action is waited for.
    /// </summary>
    [Fact]
    public async Task Start_StoppedDroplet_IsPoweredOn()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142", "off");

        var result = await Harness.Provider.StartServerAsync(ProviderHarness.On(droplet), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal("active", droplet.Status);
        Assert.Equal(["power_on"], Harness.Cloud.ActionTypesPosted(droplet.Id));
        Assert.Equal(1, Harness.Clock.Pauses);
    }

    /// <summary>
    /// A running droplet is already started and nothing is sent.
    /// </summary>
    [Fact]
    public async Task Start_RunningDroplet_IsAlreadyApplied()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");

        var result = await Harness.Provider.StartServerAsync(ProviderHarness.On(droplet), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal(0, Changes());
    }

    /// <summary>
    /// A suspended droplet is refused with AccessDenied and nothing is sent.
    /// </summary>
    [Fact]
    public async Task Start_SuspendedDroplet_IsRefusedWithAccessDenied()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142", "off");
        await MarkSuspendedAsync();

        var result = await Harness.Provider.StartServerAsync(ProviderHarness.On(droplet), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
        Assert.Equal(0, Changes());
    }

    /// <summary>
    /// A droplet that is being created, or is held for another change, cannot be acted on yet: the call throws so the
    /// host retries.
    /// </summary>
    /// <param name="status">The status of the droplet.</param>
    /// <param name="locked">Whether the platform holds the droplet.</param>
    [Theory]
    [InlineData("new", false)]
    [InlineData("off", true)]
    [InlineData("archive", false)]
    public async Task Start_DropletThatIsNotSettled_Throws(string status, bool locked)
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142", status);
        droplet.Locked = locked;

        await Assert.ThrowsAsync<DigitalOceanApiException>(
            () => Harness.Provider.StartServerAsync(ProviderHarness.On(droplet), CancellationToken.None));
        Assert.Equal(0, Changes());
    }

    /// <summary>
    /// A running droplet is shut down gracefully, and the action is waited for; the power is not cut.
    /// </summary>
    [Fact]
    public async Task Stop_RunningDroplet_IsShutDownGracefully()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");

        var result = await Harness.Provider.StopServerAsync(ProviderHarness.On(droplet), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal("off", droplet.Status);
        Assert.Equal(["shutdown"], Harness.Cloud.ActionTypesPosted(droplet.Id));
    }

    /// <summary>
    /// A shutdown that ends in an error is followed by a power off, so the droplet still stops.
    /// </summary>
    [Fact]
    public async Task Stop_ShutdownFails_CutsThePower()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        Harness.Cloud.ShutdownFails = true;

        var result = await Harness.Provider.StopServerAsync(ProviderHarness.On(droplet), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal("off", droplet.Status);
        Assert.Equal(["shutdown", "power_off"], Harness.Cloud.ActionTypesPosted(droplet.Id));
    }

    /// <summary>
    /// A shutdown that never ends is given up on after its own short deadline, not the long one, and the power is cut.
    /// </summary>
    [Fact]
    public async Task Stop_ShutdownNeverEnds_CutsThePowerAfterTheShutdownDeadline()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        Harness.Cloud.ShutdownHangs = true;

        var result = await Harness.Provider.StopServerAsync(ProviderHarness.On(droplet), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal("off", droplet.Status);
        Assert.Equal(["shutdown", "power_off"], Harness.Cloud.ActionTypesPosted(droplet.Id));
        var shutdownPauses = DigitalOceanPolling.ShutdownSeconds / DigitalOceanPolling.IntervalSeconds;
        Assert.Equal(shutdownPauses + 1, Harness.Clock.Pauses);
    }

    /// <summary>
    /// A droplet that is off is already stopped and nothing is sent.
    /// </summary>
    [Fact]
    public async Task Stop_StoppedDroplet_IsAlreadyApplied()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142", "off");

        var result = await Harness.Provider.StopServerAsync(ProviderHarness.On(droplet), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal(0, Changes());
    }

    /// <summary>
    /// A running droplet is restarted, and every call restarts it again.
    /// </summary>
    [Fact]
    public async Task Reboot_RunningDroplet_IsRestartedEveryTime()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");

        var first = await Harness.Provider.RebootServerAsync(ProviderHarness.On(droplet), CancellationToken.None);
        var second = await Harness.Provider.RebootServerAsync(ProviderHarness.On(droplet), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.Equal(PanelOperationOutcome.Succeeded, second.Outcome);
        Assert.Equal(["reboot", "reboot"], Harness.Cloud.ActionTypesPosted(droplet.Id));
    }

    /// <summary>
    /// A droplet that is off is not restarted: the refusal says so and nothing is sent.
    /// </summary>
    [Fact]
    public async Task Reboot_StoppedDroplet_IsRefusedWithOther()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142", "off");

        var result = await Harness.Provider.RebootServerAsync(ProviderHarness.On(droplet), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.Equal(0, Changes());
    }

    /// <summary>
    /// A suspended droplet is not restarted.
    /// </summary>
    [Fact]
    public async Task Reboot_SuspendedDroplet_IsRefusedWithAccessDenied()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        await MarkSuspendedAsync();

        var result = await Harness.Provider.RebootServerAsync(ProviderHarness.On(droplet), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
        Assert.Equal(0, Changes());
    }

    /// <summary>
    /// A suspension marks the service first and powers the droplet off after, so the client cannot start it in
    /// between, and it writes nothing on the droplet: no tag is created or put on it.
    /// </summary>
    [Fact]
    public async Task Suspend_RunningDroplet_IsMarkedBeforeItIsPoweredOffAndNeverTagged()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        var tagsBefore = droplet.Tags.ToArray();
        var markedWhenPoweredOff = false;
        Harness.Cloud.Override = request =>
        {
            if (request.Method == HttpMethod.Post && request.Path.EndsWith("/actions", StringComparison.Ordinal))
            {
                // The in memory store completes synchronously, so reading its task result cannot block.
                markedWhenPoweredOff = Harness.Store
                    .GetAsync(DigitalOceanStoreKeys.Suspended(ProviderHarness.ServiceId), CancellationToken.None)
                    .GetAwaiter()
                    .GetResult() is not null;
            }

            return null;
        };

        var result = await Harness.Provider.SuspendServerAsync(Suspend(droplet), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.True(markedWhenPoweredOff);
        Assert.True(await IsSuspendedAsync());
        Assert.Equal("off", droplet.Status);
        Assert.Equal(tagsBefore, droplet.Tags.ToArray());
        Assert.DoesNotContain(
            Harness.Cloud.Requests,
            request => request.Path.Contains("/tags", StringComparison.Ordinal));
        Assert.Equal(["shutdown"], Harness.Cloud.ActionTypesPosted(droplet.Id));
    }

    /// <summary>
    /// A suspension powers the droplet off hard when the shutdown does not work, and the mark is set all the same.
    /// </summary>
    [Fact]
    public async Task Suspend_ShutdownFails_CutsThePower()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        Harness.Cloud.ShutdownFails = true;

        var result = await Harness.Provider.SuspendServerAsync(Suspend(droplet), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.True(await IsSuspendedAsync());
        Assert.Equal("off", droplet.Status);
        Assert.Equal(["shutdown", "power_off"], Harness.Cloud.ActionTypesPosted(droplet.Id));
    }

    /// <summary>
    /// A tag a customer put on the droplet is never touched by a suspension or its lifting.
    /// </summary>
    [Fact]
    public async Task SuspendAndUnsuspend_CustomerTags_AreLeftAlone()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        droplet.Tags.Add("owner-team");

        await Harness.Provider.SuspendServerAsync(Suspend(droplet), CancellationToken.None);
        await Harness.Provider.UnsuspendServerAsync(ProviderHarness.On(droplet), CancellationToken.None);

        Assert.Equal(["hostpanel-service-42", "owner-team"], droplet.Tags.Order().ToArray());
    }

    /// <summary>
    /// A droplet that is off is only marked: there is nothing to power off.
    /// </summary>
    [Fact]
    public async Task Suspend_StoppedDroplet_IsOnlyMarked()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142", "off");

        var result = await Harness.Provider.SuspendServerAsync(Suspend(droplet), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Empty(Harness.Cloud.ActionTypesPosted(droplet.Id));
        Assert.True(await IsSuspendedAsync());
    }

    /// <summary>
    /// A droplet that is marked and off is already suspended and nothing is sent.
    /// </summary>
    [Fact]
    public async Task Suspend_AlreadySuspendedDroplet_IsAlreadyApplied()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142", "off");
        await MarkSuspendedAsync();

        var result = await Harness.Provider.SuspendServerAsync(Suspend(droplet), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal(0, Changes());
    }

    /// <summary>
    /// A suspension of a droplet the platform does not hold is NotFound and leaves no mark behind.
    /// </summary>
    [Fact]
    public async Task Suspend_UnknownDroplet_IsNotFoundAndLeavesNoMark()
    {
        var context = ProviderHarness.OnUnknown();

        var result = await Harness.Provider.SuspendServerAsync(
            new PanelSuspendContext(context.Server, context.Service, "overdue"),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
        Assert.False(await IsSuspendedAsync());
    }

    /// <summary>
    /// A suspension is lifted by clearing the mark; the droplet stays off until the host starts it.
    /// </summary>
    [Fact]
    public async Task Unsuspend_SuspendedDroplet_LosesTheMarkAndStaysOff()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142", "off");
        await MarkSuspendedAsync();

        var result = await Harness.Provider.UnsuspendServerAsync(ProviderHarness.On(droplet), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.False(await IsSuspendedAsync());
        Assert.Equal("off", droplet.Status);
        Assert.Equal(0, Changes());
    }

    /// <summary>
    /// A droplet that is not suspended is already unsuspended and nothing is sent.
    /// </summary>
    [Fact]
    public async Task Unsuspend_DropletThatIsNotSuspended_IsAlreadyApplied()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");

        var result = await Harness.Provider.UnsuspendServerAsync(ProviderHarness.On(droplet), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal(0, Changes());
    }

    /// <summary>
    /// After a suspension the client cannot start the droplet, and after the suspension is lifted the host can.
    /// </summary>
    [Fact]
    public async Task Suspend_ThenStart_IsRefusedUntilUnsuspended()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        await Harness.Provider.SuspendServerAsync(Suspend(droplet), CancellationToken.None);

        var refused = await Harness.Provider.StartServerAsync(ProviderHarness.On(droplet), CancellationToken.None);
        await Harness.Provider.UnsuspendServerAsync(ProviderHarness.On(droplet), CancellationToken.None);
        var started = await Harness.Provider.StartServerAsync(ProviderHarness.On(droplet), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.AccessDenied, refused.Reason);
        Assert.Equal(PanelOperationOutcome.Succeeded, started.Outcome);
        Assert.Equal("active", droplet.Status);
    }
}
