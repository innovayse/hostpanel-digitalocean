using System.Globalization;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Tests.Application;

/// <summary>
/// The promises of <see cref="IVirtualServerPlugin"/> that the compiler cannot see, checked with the SDK's own
/// <see cref="VirtualServerContract"/> against the fake DigitalOcean.
/// </summary>
public sealed class DigitalOceanContractTests
{
    /// <summary>
    /// Gets the harness the test runs on.
    /// </summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>
    /// A repeated create creates one droplet and answers the same reference every time.
    /// </summary>
    [Fact]
    public async Task Create_Repeated_CreatesOnceAndKeepsTheReference()
    {
        var first = await VirtualServerContract.AssertCreateIsIdempotentAsync(
            Harness.Provider,
            ProviderHarness.Create(),
            3,
            CancellationToken.None);
        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.Equal(1, Harness.Cloud.Count(HttpMethod.Post, "droplets"));
        Assert.Single(Harness.Cloud.Droplets);
        var created = Assert.Single(Harness.Cloud.Droplets.Values);
        Assert.Equal(created.Id.ToString(CultureInfo.InvariantCulture), first.Value?.ProvisioningRef);
    }

    /// <summary>
    /// A repeated start starts once.
    /// </summary>
    [Fact]
    public async Task Start_Repeated_StartsOnce()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142", "off");
        var first = await VirtualServerContract.AssertStartIsIdempotentAsync(
            Harness.Provider,
            ProviderHarness.On(droplet),
            3,
            CancellationToken.None);
        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.Equal(["power_on"], Harness.Cloud.ActionTypesPosted(droplet.Id));
    }

    /// <summary>
    /// A repeated stop stops once.
    /// </summary>
    [Fact]
    public async Task Stop_Repeated_StopsOnce()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        var first = await VirtualServerContract.AssertStopIsIdempotentAsync(
            Harness.Provider,
            ProviderHarness.On(droplet),
            3,
            CancellationToken.None);
        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.Equal(["power_off"], Harness.Cloud.ActionTypesPosted(droplet.Id));
    }

    /// <summary>
    /// A repeated suspend tags the droplet once and powers it off once.
    /// </summary>
    [Fact]
    public async Task Suspend_Repeated_SuspendsOnce()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        var service = ProviderHarness.Service(droplet.Id.ToString(CultureInfo.InvariantCulture));
        var first = await VirtualServerContract.AssertSuspendIsIdempotentAsync(
            Harness.Provider,
            new PanelSuspendContext(ProviderHarness.Server(), service, "overdue"),
            3,
            CancellationToken.None);
        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.Equal(1, Harness.Cloud.Count(HttpMethod.Post, "tags/hostpanel-suspended/resources"));
        Assert.Equal(["power_off"], Harness.Cloud.ActionTypesPosted(droplet.Id));
        Assert.Contains("hostpanel-suspended", droplet.Tags);
    }

    /// <summary>
    /// A repeated unsuspend takes the tag off once.
    /// </summary>
    [Fact]
    public async Task Unsuspend_Repeated_UnsuspendsOnce()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142", "off");
        droplet.Tags.Add("hostpanel-suspended");
        Harness.Cloud.KnownTags.Add("hostpanel-suspended");
        var first = await VirtualServerContract.AssertUnsuspendIsIdempotentAsync(
            Harness.Provider,
            ProviderHarness.On(droplet),
            3,
            CancellationToken.None);
        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.Equal(1, Harness.Cloud.Count(HttpMethod.Delete, "tags/hostpanel-suspended/resources"));
        Assert.DoesNotContain("hostpanel-suspended", droplet.Tags);
    }

    /// <summary>
    /// A repeated terminate deletes once and then answers that the droplet is already gone.
    /// </summary>
    [Fact]
    public async Task Terminate_Repeated_DeletesOnce()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        var service = ProviderHarness.Service(droplet.Id.ToString(CultureInfo.InvariantCulture));
        var first = await VirtualServerContract.AssertTerminateIsIdempotentAsync(
            Harness.Provider,
            new PanelTerminateContext(ProviderHarness.Server(), service, "cancelled"),
            3,
            CancellationToken.None);
        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.Empty(Harness.Cloud.Droplets);
        Assert.Equal(3, Harness.Cloud.Count(HttpMethod.Delete, $"droplets/{droplet.Id}"));
    }

    /// <summary>
    /// A repeated plan change moves the droplet once.
    /// </summary>
    [Fact]
    public async Task ChangePlan_Repeated_MovesOnce()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        var service = ProviderHarness.Service(droplet.Id.ToString(CultureInfo.InvariantCulture));
        var first = await VirtualServerContract.AssertChangePlanIsIdempotentAsync(
            Harness.Provider,
            new PanelChangePackageContext(ProviderHarness.Server(), service, new PanelPackage("s-2vcpu-4gb")),
            3,
            CancellationToken.None);
        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.Equal("s-2vcpu-4gb", droplet.SizeSlug);
        Assert.Equal(["power_off", "resize", "power_on"], Harness.Cloud.ActionTypesPosted(droplet.Id));
    }

    /// <summary>
    /// Every operation answers NotFound for a droplet the platform does not hold, and the terminate
    /// answers AlreadyApplied.
    /// </summary>
    [Fact]
    public async Task UnknownServer_IsNotFound()
    {
        await VirtualServerContract.AssertUnknownServerIsNotFoundAsync(
            Harness.Provider,
            ProviderHarness.OnUnknown(),
            new PanelPackage("s-2vcpu-4gb"),
            "ubuntu-24-04-x64",
            CancellationToken.None);
    }

    /// <summary>
    /// The plan and image lists are well formed: no entry without an id or a name, none twice.
    /// </summary>
    [Fact]
    public async Task Catalogue_IsWellFormed()
    {
        await VirtualServerContract.AssertCatalogIsWellFormedAsync(
            Harness.Provider,
            new VirtualServerCatalogContext(ProviderHarness.Server()),
            CancellationToken.None);
    }

    /// <summary>
    /// A suspended droplet is not started.
    /// </summary>
    [Fact]
    public async Task Start_SuspendedServer_IsRefusedWithAccessDenied()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142", "off");
        droplet.Tags.Add("hostpanel-suspended");
        await VirtualServerContract.AssertSuspendedServerIsNotStartedAsync(
            Harness.Provider,
            ProviderHarness.On(droplet),
            CancellationToken.None);
        Assert.Equal("off", droplet.Status);
    }

    /// <summary>
    /// The usage and the console answer values, or are not supported, for a known droplet.
    /// </summary>
    [Fact]
    public async Task Reads_OfAKnownServer_AnswerValues()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        await VirtualServerContract.AssertReadsAnswerValuesAsync(
            Harness.Provider,
            ProviderHarness.On(droplet),
            CancellationToken.None);
    }

    /// <summary>
    /// The listing, followed page by page, returns every droplet exactly once.
    /// </summary>
    [Fact]
    public async Task ListServers_FollowedToTheEnd_ReturnsEveryServerOnce()
    {
        const int total = 450;
        for (var index = 0; index < total; index++)
        {
            Harness.Cloud.AddDroplet($"srv-{index}");
        }

        var all = await VirtualServerContract.AssertListServersIsCompleteAsync(
            Harness.Provider,
            ProviderHarness.Server(),
            5,
            CancellationToken.None);
        Assert.Equal(total, all.Count);
    }

    /// <summary>
    /// The connection test answers an outcome instead of throwing, whatever the platform does.
    /// </summary>
    [Fact]
    public async Task TestConnection_AnswersInsteadOfThrowing()
    {
        var connected = await VirtualServerContract.AssertTestConnectionAnswersAsync(
            Harness.Provider,
            new PanelTestConnectionContext(ProviderHarness.Server()),
            CancellationToken.None);
        var refused = await VirtualServerContract.AssertTestConnectionAnswersAsync(
            Harness.Provider,
            new PanelTestConnectionContext(ProviderHarness.Server("wrong-token")),
            CancellationToken.None);
        Assert.Equal(PanelConnectionOutcome.Connected, connected.Outcome);
        Assert.Equal(PanelConnectionOutcome.AuthenticationFailed, refused.Outcome);
    }
}
