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
    /// The tag that marks a suspended droplet.
    /// </summary>
    private const string SuspendedTag = "hostpanel-suspended";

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
        droplet.Tags.Add(SuspendedTag);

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
        droplet.Tags.Add(SuspendedTag);

        var result = await Harness.Provider.RebootServerAsync(ProviderHarness.On(droplet), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
        Assert.Equal(0, Changes());
    }

    /// <summary>
    /// A suspension tags the droplet first and powers it off after, so the client cannot start it in between.
    /// </summary>
    [Fact]
    public async Task Suspend_RunningDroplet_IsTaggedBeforeItIsPoweredOff()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");

        var result = await Harness.Provider.SuspendServerAsync(Suspend(droplet), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Contains(SuspendedTag, droplet.Tags);
        Assert.Equal("off", droplet.Status);
        var order = Harness.Cloud.Requests
            .Where(request => request.Method == HttpMethod.Post)
            .Select(request => request.Path)
            .ToArray();
        Assert.Equal(
            ["/v2/tags", "/v2/tags/hostpanel-suspended/resources", $"/v2/droplets/{droplet.Id}/actions"],
            order);
        Assert.Equal(["shutdown"], Harness.Cloud.ActionTypesPosted(droplet.Id));
    }

    /// <summary>
    /// A suspension powers the droplet off hard when the shutdown does not work, and the tag is on all the same.
    /// </summary>
    [Fact]
    public async Task Suspend_ShutdownFails_CutsThePower()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        Harness.Cloud.ShutdownFails = true;

        var result = await Harness.Provider.SuspendServerAsync(Suspend(droplet), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Contains(SuspendedTag, droplet.Tags);
        Assert.Equal("off", droplet.Status);
        Assert.Equal(["shutdown", "power_off"], Harness.Cloud.ActionTypesPosted(droplet.Id));
    }

    /// <summary>
    /// A tag the account already knows is not created again.
    /// </summary>
    [Fact]
    public async Task Suspend_KnownTag_IsNotCreatedAgain()
    {
        Harness.Cloud.KnownTags.Add(SuspendedTag);
        var droplet = Harness.Cloud.AddDroplet("web-0142");

        await Harness.Provider.SuspendServerAsync(Suspend(droplet), CancellationToken.None);

        Assert.Equal(0, Harness.Cloud.Count(HttpMethod.Post, "tags"));
        Assert.Contains(SuspendedTag, droplet.Tags);
    }

    /// <summary>
    /// A droplet that is off is only tagged: there is nothing to power off.
    /// </summary>
    [Fact]
    public async Task Suspend_StoppedDroplet_IsOnlyTagged()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142", "off");

        var result = await Harness.Provider.SuspendServerAsync(Suspend(droplet), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Empty(Harness.Cloud.ActionTypesPosted(droplet.Id));
        Assert.Contains(SuspendedTag, droplet.Tags);
    }

    /// <summary>
    /// A droplet that is tagged and off is already suspended and nothing is sent.
    /// </summary>
    [Fact]
    public async Task Suspend_AlreadySuspendedDroplet_IsAlreadyApplied()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142", "off");
        droplet.Tags.Add(SuspendedTag);

        var result = await Harness.Provider.SuspendServerAsync(Suspend(droplet), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal(0, Changes());
    }

    /// <summary>
    /// A tag the platform refuses to put on leaves the droplet running: it is not powered off without its mark.
    /// </summary>
    [Fact]
    public async Task Suspend_TagRefused_LeavesTheDropletRunning()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        Harness.Cloud.Override = request => request.Path.EndsWith("/resources", StringComparison.Ordinal)
            ? FakeDigitalOcean.Error(HttpStatusCode.Forbidden, "forbidden")
            : null;

        var result = await Harness.Provider.SuspendServerAsync(Suspend(droplet), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
        Assert.Equal("active", droplet.Status);
        Assert.Empty(Harness.Cloud.ActionTypesPosted(droplet.Id));
    }

    /// <summary>
    /// A suspension is lifted by taking the tag off; the droplet stays off until the host starts it.
    /// </summary>
    [Fact]
    public async Task Unsuspend_SuspendedDroplet_LosesTheTagAndStaysOff()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142", "off");
        droplet.Tags.Add(SuspendedTag);
        Harness.Cloud.KnownTags.Add(SuspendedTag);

        var result = await Harness.Provider.UnsuspendServerAsync(ProviderHarness.On(droplet), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.DoesNotContain(SuspendedTag, droplet.Tags);
        Assert.Equal("off", droplet.Status);
        Assert.Empty(Harness.Cloud.ActionTypesPosted(droplet.Id));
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
