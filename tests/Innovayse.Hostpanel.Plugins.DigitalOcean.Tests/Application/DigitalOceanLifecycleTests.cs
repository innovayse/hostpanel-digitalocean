using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Tests.Application;

/// <summary>
/// Terminate, rebuild, change plan and reset the root password: what each one sends, what it refuses and what it never
/// takes for a success.
/// </summary>
public sealed class DigitalOceanLifecycleTests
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
    /// Builds a terminate context for a service.
    /// </summary>
    /// <param name="service">The service.</param>
    /// <returns>The context.</returns>
    private static PanelTerminateContext Terminate(PanelService service)
    {
        return new PanelTerminateContext(ProviderHarness.Server(), service, "cancelled");
    }

    /// <summary>
    /// Builds a rebuild context for a droplet.
    /// </summary>
    /// <param name="droplet">The droplet.</param>
    /// <param name="image">The image slug.</param>
    /// <returns>The context.</returns>
    private static VirtualServerRebuildContext Rebuild(FakeDroplet droplet, string image = "debian-12-x64")
    {
        var context = ProviderHarness.On(droplet);
        return new VirtualServerRebuildContext(context.Server, context.Service, image, ProviderHarness.SamplePassword);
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
    /// Builds a password reset for a droplet.
    /// </summary>
    /// <param name="droplet">The droplet.</param>
    /// <returns>The context.</returns>
    private static PanelChangePasswordContext Reset(FakeDroplet droplet)
    {
        var context = ProviderHarness.On(droplet);
        return new PanelChangePasswordContext(context.Server, context.Service, ProviderHarness.SamplePassword);
    }

    /// <summary>
    /// Checks that a request holds the root password neither in its address nor in its body.
    /// </summary>
    /// <param name="request">The request.</param>
    private static void AssertNoPassword(RecordedRequest request)
    {
        Assert.DoesNotContain(ProviderHarness.SamplePassword, request.Body + request.Path, StringComparison.Ordinal);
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
    /// A reference the plugin never issued names no droplet, so nothing is sent and nothing is left to delete.
    /// </summary>
    [Fact]
    public async Task Terminate_ReferenceTheHostNeverGot_IsAlreadyAppliedWithoutARequest()
    {
        var result = await Harness.Provider.TerminateServerAsync(
            Terminate(ProviderHarness.Service(null)),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Empty(Harness.Cloud.Requests);
    }

    /// <summary>
    /// A droplet is gone only when the platform says so with its own 404 and its own id. A 404 with another id, or
    /// from a proxy in front of the platform, is not that answer and is thrown, so a droplet that bills is
    /// never forgotten.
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
    /// A rebuild posts the image slug, waits for the action and answers that no password was generated.
    /// </summary>
    [Fact]
    public async Task Rebuild_ExistingDroplet_InstallsTheImage()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");

        var result = await Harness.Provider.RebuildServerAsync(Rebuild(droplet), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Null(result.Value?.GeneratedPassword);
        Assert.Equal("debian-12-x64", droplet.Image);
        Assert.Equal(["rebuild"], Harness.Cloud.ActionTypesPosted(droplet.Id));
        Assert.Equal(1, Harness.Clock.Pauses);
    }

    /// <summary>
    /// The password the host sends with a rebuild is never sent to the platform.
    /// </summary>
    [Fact]
    public async Task Rebuild_Password_IsNeverSent()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");

        await Harness.Provider.RebuildServerAsync(Rebuild(droplet), CancellationToken.None);

        Assert.All(Harness.Cloud.Requests, AssertNoPassword);
    }

    /// <summary>
    /// An image the platform does not offer, a retired one and a text that is not a slug are refused with ImageUnknown
    /// and nothing is erased.
    /// </summary>
    /// <param name="image">The image slug.</param>
    [Theory]
    [InlineData("nope-1")]
    [InlineData("ubuntu-18-04-x64")]
    [InlineData("debian/../x")]
    public async Task Rebuild_UnknownImage_IsRefusedWithImageUnknown(string image)
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");

        var result = await Harness.Provider.RebuildServerAsync(Rebuild(droplet, image), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.ImageUnknown, result.Reason);
        Assert.Empty(Harness.Cloud.ActionTypesPosted(droplet.Id));
    }

    /// <summary>
    /// A suspended droplet is not rebuilt.
    /// </summary>
    [Fact]
    public async Task Rebuild_SuspendedDroplet_IsRefusedWithAccessDenied()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142", "off");
        droplet.Tags.Add(SuspendedTag);

        var result = await Harness.Provider.RebuildServerAsync(Rebuild(droplet), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
        Assert.Empty(Harness.Cloud.ActionTypesPosted(droplet.Id));
    }

    /// <summary>
    /// A droplet held for another change is not rebuilt yet: the call throws so the host retries.
    /// </summary>
    [Fact]
    public async Task Rebuild_LockedDroplet_Throws()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        droplet.Locked = true;

        await Assert.ThrowsAsync<DigitalOceanApiException>(
            () => Harness.Provider.RebuildServerAsync(Rebuild(droplet), CancellationToken.None));
    }

    /// <summary>
    /// A running droplet moves to a larger plan with its disk grown, and ends running as it began.
    /// </summary>
    [Fact]
    public async Task ChangePlan_RunningDroplet_IsPoweredOffResizedAndPoweredOn()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");

        var result = await Harness.Provider.ChangePlanAsync(Plan(droplet, "s-2vcpu-4gb"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal("s-2vcpu-4gb", droplet.SizeSlug);
        Assert.Equal(80, droplet.DiskGigabytes);
        Assert.Equal("active", droplet.Status);
        Assert.Equal(["power_off", "resize", "power_on"], Harness.Cloud.ActionTypesPosted(droplet.Id));
        var resize = Harness.Cloud.Requests.Single(
            request => request.Body.Contains("\"resize\"", StringComparison.Ordinal));
        Assert.Equal("""{"type":"resize","size":"s-2vcpu-4gb","disk":true}""", resize.Body);
    }

    /// <summary>
    /// A droplet that is off is resized and stays off.
    /// </summary>
    [Fact]
    public async Task ChangePlan_StoppedDroplet_StaysOff()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142", "off");

        var result = await Harness.Provider.ChangePlanAsync(Plan(droplet, "s-2vcpu-4gb"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal("off", droplet.Status);
        Assert.Equal(["resize"], Harness.Cloud.ActionTypesPosted(droplet.Id));
    }

    /// <summary>
    /// A droplet already on the plan is a success and nothing is sent.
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
        droplet.Tags.Add(SuspendedTag);

        var result = await Harness.Provider.ChangePlanAsync(Plan(droplet, "s-2vcpu-4gb"), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
        Assert.Empty(Harness.Cloud.ActionTypesPosted(droplet.Id));
    }

    /// <summary>
    /// A resize the platform answers with an unprocessable input throws: the same answer also covers a droplet that is
    /// busy, so it is never read as a final refusal. The droplet was powered off and the retry finds it off.
    /// </summary>
    [Fact]
    public async Task ChangePlan_ResizeAnsweredUnprocessable_Throws()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        Harness.Cloud.Override = request => request.Body.Contains("\"resize\"", StringComparison.Ordinal)
            ? FakeDigitalOcean.Error(HttpStatusCode.UnprocessableEntity, "unprocessable_entity")
            : null;

        await Assert.ThrowsAsync<DigitalOceanApiException>(
            () => Harness.Provider.ChangePlanAsync(Plan(droplet, "s-2vcpu-4gb"), CancellationToken.None));
        Harness.Cloud.Override = null;

        var retry = await Harness.Provider.ChangePlanAsync(Plan(droplet, "s-2vcpu-4gb"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, retry.Outcome);
        Assert.Equal("s-2vcpu-4gb", droplet.SizeSlug);
    }

    /// <summary>
    /// A password reset of a running droplet posts the reset action and answers that no password is returned, because
    /// the platform mails it to the owner of the account.
    /// </summary>
    [Fact]
    public async Task ResetRootPassword_RunningDroplet_PostsTheResetAndAnswersNoPassword()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");

        var result = await Harness.Provider.ResetRootPasswordAsync(Reset(droplet), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Null(result.Value?.GeneratedPassword);
        Assert.Equal(["password_reset"], Harness.Cloud.ActionTypesPosted(droplet.Id));
        Assert.All(Harness.Cloud.Requests, AssertNoPassword);
    }

    /// <summary>
    /// A droplet that is off is refused with Other and nothing is sent.
    /// </summary>
    [Fact]
    public async Task ResetRootPassword_StoppedDroplet_IsRefusedWithOther()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142", "off");

        var result = await Harness.Provider.ResetRootPasswordAsync(Reset(droplet), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.Empty(Harness.Cloud.ActionTypesPosted(droplet.Id));
    }

    /// <summary>
    /// A suspended droplet's password is not reset.
    /// </summary>
    [Fact]
    public async Task ResetRootPassword_SuspendedDroplet_IsRefusedWithAccessDenied()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        droplet.Tags.Add(SuspendedTag);

        var result = await Harness.Provider.ResetRootPasswordAsync(Reset(droplet), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
        Assert.Empty(Harness.Cloud.ActionTypesPosted(droplet.Id));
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
        Assert.Equal(["""{"type":"power_off"}""", """{"type":"power_on"}"""], bodies);
        Assert.DoesNotContain(FakeDigitalOcean.Token, string.Concat(bodies), StringComparison.Ordinal);
    }
}
