using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Enums;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Tests.Application;

/// <summary>
/// Terminate, change plan, rebuild and reset the root password: what each one sends, what it refuses and what it never
/// takes for a success.
/// </summary>
public sealed class DigitalOceanLifecycleTests
{
    /// <summary>
    /// Gets the harness the test runs on.
    /// </summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>
    /// Reads whether the sample service is marked as waiting to be powered on after a plan change.
    /// </summary>
    /// <returns>Whether the mark is set.</returns>
    private Task<bool> IsAwaitingPowerOnAsync()
    {
        return Harness.State.IsAwaitingPowerOnAsync(ProviderHarness.ServiceId, CancellationToken.None);
    }

    /// <summary>
    /// Builds a terminate context for a service.
    /// </summary>
    /// <param name="service">The service.</param>
    /// <returns>The context.</returns>
    private static PanelTerminateContext Terminate(PanelService service)
    {
        return new PanelTerminateContext(ProviderHarness.Server(), service, "cancelled");
    }

    /// <summary>
    /// Builds a plan change for a droplet.
    /// </summary>
    /// <param name="droplet">The droplet.</param>
    /// <param name="plan">The size slug.</param>
    /// <returns>The context.</returns>
    private static PanelChangePackageContext Plan(FakeDroplet droplet, string plan)
    {
        var context = ProviderHarness.On(droplet);
        return new PanelChangePackageContext(context.Server, context.Service, new PanelPackage(plan));
    }

    /// <summary>
    /// Builds a plan change for a service the host has no droplet reference for.
    /// </summary>
    /// <param name="plan">The size slug.</param>
    /// <returns>The context.</returns>
    private static PanelChangePackageContext PlanWithoutReference(string plan)
    {
        return new PanelChangePackageContext(
            ProviderHarness.Server(),
            ProviderHarness.Service(null),
            new PanelPackage(plan));
    }

    /// <summary>
    /// Lists the requests that change something, in order, as method and last path segment.
    /// </summary>
    /// <returns>The requests.</returns>
    private string[] ChangeRequests()
    {
        return Harness.Cloud.Requests
            .Where(request => request.Method != HttpMethod.Get)
            .Select(request => $"{request.Method} {request.Path.Split('/')[^1]}")
            .ToArray();
    }

    /// <summary>
    /// An existing droplet is deleted for good.
    /// </summary>
    [Fact]
    public async Task Terminate_ExistingDroplet_IsDeleted()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");

        var result = await Harness.Provider.TerminateServerAsync(
            Terminate(ProviderHarness.On(droplet).Service),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Empty(Harness.Cloud.Droplets);
    }

    /// <summary>
    /// A droplet the platform says it does not hold, with its own error id, is already gone.
    /// </summary>
    [Fact]
    public async Task Terminate_MissingDroplet_IsAlreadyApplied()
    {
        var result = await Harness.Provider.TerminateServerAsync(
            Terminate(ProviderHarness.OnUnknown().Service),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
    }

    /// <summary>
    /// A deleted droplet leaves no mark of its service in the plugin store.
    /// </summary>
    [Fact]
    public async Task Terminate_ExistingDroplet_ClearsTheMarksOfTheService()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        await Harness.State.SetSuspendedAsync(ProviderHarness.ServiceId, true, CancellationToken.None);
        await Harness.State.SetAwaitingPowerOnAsync(ProviderHarness.ServiceId, true, CancellationToken.None);

        await Harness.Provider.TerminateServerAsync(
            Terminate(ProviderHarness.On(droplet).Service),
            CancellationToken.None);

        Assert.False(await Harness.State.IsSuspendedAsync(ProviderHarness.ServiceId, CancellationToken.None));
        Assert.False(await Harness.State.IsAwaitingPowerOnAsync(ProviderHarness.ServiceId, CancellationToken.None));
    }

    /// <summary>
    /// A droplet the platform no longer holds also leaves no mark of its service behind.
    /// </summary>
    [Fact]
    public async Task Terminate_MissingDroplet_ClearsTheMarksOfTheService()
    {
        await Harness.State.SetSuspendedAsync(ProviderHarness.ServiceId, true, CancellationToken.None);
        await Harness.State.SetAwaitingPowerOnAsync(ProviderHarness.ServiceId, true, CancellationToken.None);

        await Harness.Provider.TerminateServerAsync(
            Terminate(ProviderHarness.OnUnknown().Service),
            CancellationToken.None);

        Assert.False(await Harness.State.IsSuspendedAsync(ProviderHarness.ServiceId, CancellationToken.None));
        Assert.False(await Harness.State.IsAwaitingPowerOnAsync(ProviderHarness.ServiceId, CancellationToken.None));
    }

    /// <summary>
    /// A reference the plugin never issued names no droplet, so nothing is sent and nothing is left to delete.
    /// </summary>
    [Fact]
    public async Task Terminate_ReferenceThePluginNeverIssued_IsAlreadyAppliedWithoutARequest()
    {
        var result = await Harness.Provider.TerminateServerAsync(
            Terminate(ProviderHarness.Service("not-a-droplet")),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Empty(Harness.Cloud.Requests);
    }

    /// <summary>
    /// A create that ended before its answer reached the host left a droplet and no reference. A terminate looks for
    /// the droplet that carries the tag of the service and deletes it, because it bills, and leaves the droplets of
    /// other services alone.
    /// </summary>
    [Fact]
    public async Task Terminate_ReferenceTheHostNeverGot_DeletesTheDropletOfTheServiceTag()
    {
        Harness.Cloud.AddDroplet("web-0142", serviceId: 42);
        var other = Harness.Cloud.AddDroplet("web-0900", serviceId: 7);

        var result = await Harness.Provider.TerminateServerAsync(
            Terminate(ProviderHarness.Service(null)),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(other.Id, Assert.Single(Harness.Cloud.Droplets.Keys));
    }

    /// <summary>
    /// Two droplets that carry the tag of one service cannot be told apart, so a terminate without a reference throws
    /// as every other read of such a service does, and deletes neither.
    /// </summary>
    [Fact]
    public async Task Terminate_ReferenceTheHostNeverGotAndTwoTaggedDroplets_ThrowsAndDeletesNothing()
    {
        Harness.Cloud.AddDroplet("web-0142", serviceId: 42);
        Harness.Cloud.AddDroplet("web-0143", serviceId: 42);

        var thrown = await Assert.ThrowsAsync<DigitalOceanApiException>(
            () => Harness.Provider.TerminateServerAsync(
                Terminate(ProviderHarness.Service(null)),
                CancellationToken.None));

        Assert.Equal(DigitalOceanApiFailureKind.InvalidAnswer, thrown.Kind);
        Assert.Equal(2, Harness.Cloud.Droplets.Count);
        Assert.DoesNotContain(Harness.Cloud.Requests, request => request.Method == HttpMethod.Delete);
    }

    /// <summary>
    /// A service without a reference and without a tagged droplet has nothing to delete: already applied, and no
    /// droplet is touched.
    /// </summary>
    [Fact]
    public async Task Terminate_ReferenceTheHostNeverGotAndNoTaggedDroplet_IsAlreadyApplied()
    {
        Harness.Cloud.AddDroplet("web-0900", serviceId: 7);

        var result = await Harness.Provider.TerminateServerAsync(
            Terminate(ProviderHarness.Service(null)),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Single(Harness.Cloud.Droplets);
        Assert.DoesNotContain(Harness.Cloud.Requests, request => request.Method == HttpMethod.Delete);
    }

    /// <summary>
    /// A token that may not list the droplets cannot prove that none is left, so the terminate is refused.
    /// </summary>
    [Fact]
    public async Task Terminate_ReferenceTheHostNeverGotAndListingForbidden_IsRefused()
    {
        Harness.Cloud.AddDroplet("web-0142", serviceId: 42);
        Harness.Cloud.Override = request => request.Method == HttpMethod.Get
            ? FakeDigitalOcean.Error(HttpStatusCode.Forbidden, "forbidden")
            : null;

        var result = await Harness.Provider.TerminateServerAsync(
            Terminate(ProviderHarness.Service(null)),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
        Assert.Single(Harness.Cloud.Droplets);
    }

    /// <summary>
    /// A droplet is gone only when the platform says so with its own 404 and its own id. A 404 with another id, or from
    /// a proxy in front of the platform, is not that answer and is thrown, so a droplet that bills is never forgotten.
    /// </summary>
    /// <param name="id">
    /// The error id of the 404, or <see langword="null"/> for a body that is not the platform's.
    /// </param>
    [Theory]
    [InlineData("droplet_gone")]
    [InlineData("unauthorized")]
    [InlineData(null)]
    public async Task Terminate_NotFoundWithoutThePlatformsId_Throws(string? id)
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        var notThePlatform = new HttpResponseMessage(HttpStatusCode.NotFound)
        {
            Content = new StringContent("<html>not found</html>"),
        };
        Harness.Cloud.Override = request => request.Method == HttpMethod.Delete
            ? id is null ? notThePlatform : FakeDigitalOcean.Error(HttpStatusCode.NotFound, id)
            : null;

        await Assert.ThrowsAsync<DigitalOceanApiException>(
            () => Harness.Provider.TerminateServerAsync(
                Terminate(ProviderHarness.On(droplet).Service),
                CancellationToken.None));
        Assert.Single(Harness.Cloud.Droplets);
    }

    /// <summary>
    /// A rate limit and a server error on a delete throw instead of answering that the droplet is gone.
    /// </summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="id">The error id.</param>
    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests, "too_many_requests")]
    [InlineData(HttpStatusCode.InternalServerError, "server_error")]
    [InlineData(HttpStatusCode.ServiceUnavailable, "not_found")]
    public async Task Terminate_TransientAnswer_Throws(HttpStatusCode status, string id)
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        Harness.Cloud.Override = request =>
            request.Method == HttpMethod.Delete ? FakeDigitalOcean.Error(status, id) : null;

        await Assert.ThrowsAsync<DigitalOceanApiException>(
            () => Harness.Provider.TerminateServerAsync(
                Terminate(ProviderHarness.On(droplet).Service),
                CancellationToken.None));
    }

    /// <summary>
    /// A token that may not delete is a refusal, and the droplet stays: it is not called gone.
    /// </summary>
    [Fact]
    public async Task Terminate_Forbidden_IsRefusedAndTheDropletStays()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        Harness.Cloud.Override = request => request.Method == HttpMethod.Delete
            ? FakeDigitalOcean.Error(HttpStatusCode.Forbidden, "forbidden")
            : null;

        var result = await Harness.Provider.TerminateServerAsync(
            Terminate(ProviderHarness.On(droplet).Service),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
        Assert.Single(Harness.Cloud.Droplets);
    }

    /// <summary>
    /// A rebuild cannot apply the password the host asks for, so it is not supported and changes nothing: the host
    /// never believes a password was set that was not.
    /// </summary>
    [Fact]
    public async Task Rebuild_IsNotSupportedAndChangesNothing()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        var context = ProviderHarness.On(droplet);

        var result = await Harness.Provider.RebuildServerAsync(
            new VirtualServerRebuildContext(
                context.Server,
                context.Service,
                "debian-12-x64",
                ProviderHarness.SamplePassword),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotSupported, result.Outcome);
        Assert.Null(result.Value);
        Assert.DoesNotContain(Harness.Cloud.Requests, request => request.Method != HttpMethod.Get);
        Assert.Equal("active", droplet.Status);
    }

    /// <summary>
    /// A root password reset cannot set the password the host asks for, so it is not supported and changes nothing.
    /// </summary>
    [Fact]
    public async Task ResetRootPassword_IsNotSupportedAndChangesNothing()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        var context = ProviderHarness.On(droplet);

        var result = await Harness.Provider.ResetRootPasswordAsync(
            new PanelChangePasswordContext(context.Server, context.Service, ProviderHarness.SamplePassword),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotSupported, result.Outcome);
        Assert.Null(result.Value);
        Assert.DoesNotContain(Harness.Cloud.Requests, request => request.Method != HttpMethod.Get);
        Assert.Equal("active", droplet.Status);
    }

    /// <summary>
    /// A rebuild and a password reset of a droplet the platform does not hold are NotFound, as the contract of the SDK
    /// wants, and not NotSupported.
    /// </summary>
    [Fact]
    public async Task RebuildAndResetRootPassword_MissingDroplet_AreNotFound()
    {
        var context = ProviderHarness.OnUnknown();

        var rebuild = await Harness.Provider.RebuildServerAsync(
            new VirtualServerRebuildContext(context.Server, context.Service, "debian-12-x64", "x"),
            CancellationToken.None);
        var reset = await Harness.Provider.ResetRootPasswordAsync(
            new PanelChangePasswordContext(context.Server, context.Service, "x"),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, rebuild.Outcome);
        Assert.Equal(PanelOperationOutcome.NotFound, reset.Outcome);
    }

    /// <summary>
    /// A running droplet moves to a larger plan with its disk grown, and ends running as it began. It is marked before
    /// the power goes and the mark is taken off after the power is back.
    /// </summary>
    [Fact]
    public async Task ChangePlan_RunningDroplet_IsMarkedPoweredOffResizedPoweredOnAndUnmarked()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");

        var result = await Harness.Provider.ChangePlanAsync(Plan(droplet, "s-2vcpu-4gb"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal("s-2vcpu-4gb", droplet.SizeSlug);
        Assert.Equal(80, droplet.DiskGigabytes);
        Assert.Equal("active", droplet.Status);
        Assert.False(await IsAwaitingPowerOnAsync());
        Assert.Equal(["shutdown", "resize", "power_on"], Harness.Cloud.ActionTypesPosted(droplet.Id));
        Assert.Equal(["POST actions", "POST actions", "POST actions"], ChangeRequests());
        var resize = Harness.Cloud.Requests.Single(
            request => request.Body.Contains("\"resize\"", StringComparison.Ordinal));
        Assert.Equal("""{"type":"resize","size":"s-2vcpu-4gb","disk":true}""", resize.Body);
    }

    /// <summary>
    /// A droplet that is off is resized and stays off, and is not marked.
    /// </summary>
    [Fact]
    public async Task ChangePlan_StoppedDroplet_StaysOff()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142", "off");

        var result = await Harness.Provider.ChangePlanAsync(Plan(droplet, "s-2vcpu-4gb"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal("off", droplet.Status);
        Assert.Equal(["resize"], Harness.Cloud.ActionTypesPosted(droplet.Id));
        Assert.Equal(["POST actions"], ChangeRequests());
    }

    /// <summary>
    /// A droplet already on the plan and not waiting to be started is a success and nothing is sent.
    /// </summary>
    [Fact]
    public async Task ChangePlan_AlreadyOnThePlan_IsAlreadyApplied()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");

        var result = await Harness.Provider.ChangePlanAsync(Plan(droplet, "s-1vcpu-2gb"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Empty(Harness.Cloud.ActionTypesPosted(droplet.Id));
    }

    /// <summary>
    /// A plan the platform does not offer, one it no longer sells and a text that is not a slug are refused with
    /// PackageUnknown and the droplet is left running.
    /// </summary>
    /// <param name="plan">The size slug.</param>
    [Theory]
    [InlineData("s-9vcpu-99gb")]
    [InlineData("s-legacy-1gb")]
    [InlineData("S 1/2")]
    public async Task ChangePlan_UnknownPlan_IsRefusedWithPackageUnknown(string plan)
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");

        var result = await Harness.Provider.ChangePlanAsync(Plan(droplet, plan), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.PackageUnknown, result.Reason);
        Assert.Empty(Harness.Cloud.ActionTypesPosted(droplet.Id));
    }

    /// <summary>
    /// A plan with a smaller disk than the droplet has is refused, because a grown disk cannot shrink, and nothing is
    /// powered off.
    /// </summary>
    [Fact]
    public async Task ChangePlan_SmallerDisk_IsRefusedWithOtherAndNothingIsStopped()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142", sizeSlug: "s-2vcpu-4gb");

        var result = await Harness.Provider.ChangePlanAsync(Plan(droplet, "s-1vcpu-2gb"), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.Empty(Harness.Cloud.ActionTypesPosted(droplet.Id));
        Assert.Equal("active", droplet.Status);
    }

    /// <summary>
    /// A suspended droplet is not moved.
    /// </summary>
    [Fact]
    public async Task ChangePlan_SuspendedDroplet_IsRefusedWithAccessDenied()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142", "off");
        await Harness.State.SetSuspendedAsync(ProviderHarness.ServiceId, true, CancellationToken.None);

        var result = await Harness.Provider.ChangePlanAsync(Plan(droplet, "s-2vcpu-4gb"), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
        Assert.Empty(Harness.Cloud.ActionTypesPosted(droplet.Id));
    }

    /// <summary>
    /// A resize the platform answers with an unprocessable input throws: the same answer also covers a droplet that is
    /// busy, so it is never read as a final refusal. The droplet was powered off and marked as running, so the retry
    /// resizes it, starts it again and takes the mark off.
    /// </summary>
    [Fact]
    public async Task ChangePlan_ResizeAnsweredUnprocessable_ThrowsAndTheRetryRestoresTheRunningState()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        Harness.Cloud.Override = request => request.Body.Contains("\"resize\"", StringComparison.Ordinal)
            ? FakeDigitalOcean.Error(HttpStatusCode.UnprocessableEntity, "unprocessable_entity")
            : null;

        await Assert.ThrowsAsync<DigitalOceanApiException>(
            () => Harness.Provider.ChangePlanAsync(Plan(droplet, "s-2vcpu-4gb"), CancellationToken.None));
        Harness.Cloud.Override = null;
        Assert.Equal("off", droplet.Status);
        Assert.True(await IsAwaitingPowerOnAsync());

        var retry = await Harness.Provider.ChangePlanAsync(Plan(droplet, "s-2vcpu-4gb"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, retry.Outcome);
        Assert.Equal("s-2vcpu-4gb", droplet.SizeSlug);
        Assert.Equal("active", droplet.Status);
        Assert.False(await IsAwaitingPowerOnAsync());
    }

    /// <summary>
    /// A resize the platform refuses outright is final, as a retry would meet the same refusal: the droplet that was
    /// powered off for it is started again, the mark is taken off, and the refusal is the answer.
    /// </summary>
    [Fact]
    public async Task ChangePlan_ResizeRefused_StartsTheDropletAgainUnmarksItAndAnswersTheRefusal()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        Harness.Cloud.Override = request => request.Body.Contains("\"resize\"", StringComparison.Ordinal)
            ? FakeDigitalOcean.Error(HttpStatusCode.Forbidden, "forbidden")
            : null;

        var result = await Harness.Provider.ChangePlanAsync(Plan(droplet, "s-2vcpu-4gb"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
        Assert.Equal("s-1vcpu-2gb", droplet.SizeSlug);
        Assert.Equal("active", droplet.Status);
        Assert.False(await IsAwaitingPowerOnAsync());
        Assert.Equal(["shutdown", "resize", "power_on"], Harness.Cloud.ActionTypesPosted(droplet.Id));
    }

    /// <summary>
    /// A power off the platform refuses outright leaves the droplet running, so nothing is powered on: the mark is
    /// taken off and the refusal is the answer.
    /// </summary>
    [Fact]
    public async Task ChangePlan_PowerOffRefused_UnmarksTheRunningDropletAndAnswersTheRefusal()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        Harness.Cloud.Override = request => request.Body.Contains("shutdown", StringComparison.Ordinal)
            ? FakeDigitalOcean.Error(HttpStatusCode.Forbidden, "forbidden")
            : null;

        var result = await Harness.Provider.ChangePlanAsync(Plan(droplet, "s-2vcpu-4gb"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
        Assert.Equal("s-1vcpu-2gb", droplet.SizeSlug);
        Assert.Equal("active", droplet.Status);
        Assert.False(await IsAwaitingPowerOnAsync());
        Assert.Equal(["shutdown"], Harness.Cloud.ActionTypesPosted(droplet.Id));
    }

    /// <summary>
    /// A refused resize whose droplet cannot be started again answers the failure of that step, not the refusal of the
    /// resize, and the mark stays so a retry can still start the droplet.
    /// </summary>
    [Fact]
    public async Task ChangePlan_ResizeRefusedAndPowerOnRefused_AnswersThePowerOnAndKeepsTheMark()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        Harness.Cloud.Override = request => request.Body.Contains("\"resize\"", StringComparison.Ordinal)
            ? FakeDigitalOcean.Error(HttpStatusCode.Forbidden, "forbidden")
            : request.Body.Contains("power_on", StringComparison.Ordinal)
                ? FakeDigitalOcean.Error(HttpStatusCode.NotFound, "not_found")
                : null;

        var result = await Harness.Provider.ChangePlanAsync(Plan(droplet, "s-2vcpu-4gb"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
        Assert.Equal("off", droplet.Status);
        Assert.True(await IsAwaitingPowerOnAsync());
    }

    /// <summary>
    /// A power on that fails after the resize leaves the droplet off, on the new size and marked. The retry finds it
    /// already on the plan, and still starts it again and takes the mark off.
    /// </summary>
    [Fact]
    public async Task ChangePlan_PowerOnFailsAfterTheResize_TheRetryStartsTheDroplet()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        Harness.Cloud.Override = request => request.Body.Contains("power_on", StringComparison.Ordinal)
            ? FakeDigitalOcean.Error(HttpStatusCode.ServiceUnavailable, "service_unavailable")
            : null;

        await Assert.ThrowsAsync<DigitalOceanApiException>(
            () => Harness.Provider.ChangePlanAsync(Plan(droplet, "s-2vcpu-4gb"), CancellationToken.None));
        Harness.Cloud.Override = null;
        Assert.Equal("s-2vcpu-4gb", droplet.SizeSlug);
        Assert.Equal("off", droplet.Status);

        var retry = await Harness.Provider.ChangePlanAsync(Plan(droplet, "s-2vcpu-4gb"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, retry.Outcome);
        Assert.Equal("active", droplet.Status);
        Assert.False(await IsAwaitingPowerOnAsync());
    }

    /// <summary>
    /// A droplet that is back on, on the new size, but still marked is only unmarked: nothing is powered.
    /// </summary>
    [Fact]
    public async Task ChangePlan_RunningOnThePlanButStillMarked_IsOnlyUnmarked()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142", sizeSlug: "s-2vcpu-4gb");
        await Harness.State.SetAwaitingPowerOnAsync(ProviderHarness.ServiceId, true, CancellationToken.None);

        var result = await Harness.Provider.ChangePlanAsync(Plan(droplet, "s-2vcpu-4gb"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Empty(Harness.Cloud.ActionTypesPosted(droplet.Id));
        Assert.False(await IsAwaitingPowerOnAsync());
    }

    /// <summary>
    /// A service the host has no reference for is moved by the droplet that carries the tag of the service.
    /// </summary>
    [Fact]
    public async Task ChangePlan_ReferenceTheHostNeverGot_MovesTheDropletOfTheServiceTag()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142", "off", serviceId: 42);
        Harness.Cloud.AddDroplet("web-0900", "off", serviceId: 7);

        var context = PlanWithoutReference("s-2vcpu-4gb");

        var result = await Harness.Provider.ChangePlanAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal("s-2vcpu-4gb", droplet.SizeSlug);
    }

    /// <summary>
    /// A service without a reference and without a tagged droplet is not found.
    /// </summary>
    [Fact]
    public async Task ChangePlan_ReferenceTheHostNeverGotAndNoTaggedDroplet_IsNotFound()
    {
        Harness.Cloud.AddDroplet("web-0900", "off", serviceId: 7);

        var context = PlanWithoutReference("s-2vcpu-4gb");

        var result = await Harness.Provider.ChangePlanAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
    }

    /// <summary>
    /// Two droplets that carry the tag of one service cannot be told apart, so the change is thrown, not guessed.
    /// </summary>
    [Fact]
    public async Task ChangePlan_ReferenceTheHostNeverGotAndTwoTaggedDroplets_Throws()
    {
        Harness.Cloud.AddDroplet("web-0142", "off", serviceId: 42);
        Harness.Cloud.AddDroplet("web-0143", "off", serviceId: 42);

        var thrown = await Assert.ThrowsAsync<DigitalOceanApiException>(
            () => Harness.Provider.ChangePlanAsync(PlanWithoutReference("s-2vcpu-4gb"), CancellationToken.None));

        Assert.Equal(DigitalOceanApiFailureKind.InvalidAnswer, thrown.Kind);
    }

    /// <summary>
    /// A droplet held for another change is not moved yet: the call throws with the busy kind so the host retries.
    /// </summary>
    [Fact]
    public async Task ChangePlan_LockedDroplet_ThrowsAsBusy()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        droplet.Locked = true;

        var thrown = await Assert.ThrowsAsync<DigitalOceanApiException>(
            () => Harness.Provider.ChangePlanAsync(Plan(droplet, "s-2vcpu-4gb"), CancellationToken.None));

        Assert.Equal(DigitalOceanApiFailureKind.Busy, thrown.Kind);
        Assert.Null(thrown.HttpStatus);
    }

    /// <summary>
    /// Every droplet change leaves an action body that holds no more than its own members: no password, no token.
    /// </summary>
    [Fact]
    public async Task Changes_BodiesHoldOnlyTheirOwnMembers()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");

        await Harness.Provider.StopServerAsync(ProviderHarness.On(droplet), CancellationToken.None);
        await Harness.Provider.StartServerAsync(ProviderHarness.On(droplet), CancellationToken.None);

        var bodies = Harness.Cloud.Requests
            .Where(request => request.Method == HttpMethod.Post)
            .Select(request => request.Body)
            .ToArray();
        Assert.Equal(["""{"type":"shutdown"}""", """{"type":"power_on"}"""], bodies);
        Assert.DoesNotContain(FakeDigitalOcean.Token, string.Concat(bodies), StringComparison.Ordinal);
    }

    /// <summary>
    /// With the disk growth switched off in the settings, the resize leaves the disk alone, so the change can be
    /// undone later.
    /// </summary>
    [Fact]
    public async Task ChangePlan_DiskGrowthSwitchedOff_SendsDiskFalseAndKeepsTheDisk()
    {
        var harness = new ProviderHarness(
            ProviderHarness.Region,
            new Dictionary<string, string?> { [DigitalOceanConfigKeys.ResizeDisk] = "false" });
        var droplet = harness.Cloud.AddDroplet("web-0142");

        var result = await harness.Provider.ChangePlanAsync(Plan(droplet, "s-2vcpu-4gb"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        var resize = harness.Cloud.Requests.Single(
            request => request.Body.Contains("\"resize\"", StringComparison.Ordinal));
        Assert.Equal("""{"type":"resize","size":"s-2vcpu-4gb","disk":false}""", resize.Body);
        Assert.Equal(50, droplet.DiskGigabytes);
        Assert.Equal("active", droplet.Status);
    }

    /// <summary>
    /// A setting that cannot be understood refuses the plan change before anything is powered off.
    /// </summary>
    [Fact]
    public async Task ChangePlan_UnusableSetting_IsRefusedAndNothingIsChanged()
    {
        var harness = new ProviderHarness(
            ProviderHarness.Region,
            new Dictionary<string, string?> { [DigitalOceanConfigKeys.ResizeDisk] = "sometimes" });
        var droplet = harness.Cloud.AddDroplet("web-0142");

        var result = await harness.Provider.ChangePlanAsync(Plan(droplet, "s-2vcpu-4gb"), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.Empty(harness.Cloud.ActionTypesPosted(droplet.Id));
        Assert.False(await harness.State.IsAwaitingPowerOnAsync(ProviderHarness.ServiceId, CancellationToken.None));
    }

    /// <summary>
    /// A plan change writes nothing on the droplet: no tag is created, put on or taken off it, and a tag a customer
    /// wrote survives.
    /// </summary>
    [Fact]
    public async Task ChangePlan_RunningDroplet_NeverTouchesTheTags()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        droplet.Tags.Add("owner-team");

        await Harness.Provider.ChangePlanAsync(Plan(droplet, "s-2vcpu-4gb"), CancellationToken.None);

        Assert.Equal(["hostpanel-service-42", "owner-team"], droplet.Tags.Order().ToArray());
        Assert.DoesNotContain(
            Harness.Cloud.Requests,
            request => request.Path.Contains("/tags", StringComparison.Ordinal));
    }

    /// <summary>
    /// A choice of the product to leave the disk alone wins over the plugin wide setting, which would grow it.
    /// </summary>
    [Fact]
    public async Task ChangePlan_ProductOptionSwitchesDiskGrowthOff_SendsDiskFalse()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        var context = Plan(droplet, "s-2vcpu-4gb") with
        {
            ProductOptions = new Dictionary<string, string> { [DigitalOceanConfigKeys.ResizeDisk] = "false" },
        };

        var result = await Harness.Provider.ChangePlanAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        var resize = Harness.Cloud.Requests.Single(
            request => request.Body.Contains("\"resize\"", StringComparison.Ordinal));
        Assert.Equal("""{"type":"resize","size":"s-2vcpu-4gb","disk":false}""", resize.Body);
        Assert.Equal(50, droplet.DiskGigabytes);
    }

    /// <summary>
    /// A choice of the product that cannot be understood refuses the plan change before anything is powered off.
    /// </summary>
    [Fact]
    public async Task ChangePlan_UnusableProductOption_IsRefusedAndNothingIsChanged()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        var context = Plan(droplet, "s-2vcpu-4gb") with
        {
            ProductOptions = new Dictionary<string, string> { [DigitalOceanConfigKeys.ResizeDisk] = "sometimes" },
        };

        var result = await Harness.Provider.ChangePlanAsync(context, CancellationToken.None);

        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.Empty(Harness.Cloud.ActionTypesPosted(droplet.Id));
    }
}
