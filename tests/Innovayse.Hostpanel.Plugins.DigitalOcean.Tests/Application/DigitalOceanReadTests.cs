using System.Globalization;
using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Application;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Tests.Application;

/// <summary>
/// The reads: usage, the absent console, the plan and image lists, the droplet listing and the connection test.
/// </summary>
public sealed class DigitalOceanReadTests
{
    /// <summary>
    /// Gets the harness the test runs on.
    /// </summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>
    /// Builds a listing request for a page cursor.
    /// </summary>
    /// <param name="cursor">The cursor, or <see langword="null"/> for the first page.</param>
    /// <returns>The context.</returns>
    private static PanelListAccountsContext List(string? cursor)
    {
        return new PanelListAccountsContext(ProviderHarness.Server(), cursor);
    }

    /// <summary>
    /// The usage has the power state and the memory and disk the size gives, and nothing the platform does not report.
    /// </summary>
    [Fact]
    public async Task Usage_RunningDroplet_ReportsTheStateAndTheLimits()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");

        var result = await Harness.Provider.GetServerUsageAsync(ProviderHarness.On(droplet), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        var usage = result.Value;
        Assert.Equal(VirtualServerPowerState.Running, usage?.State);
        Assert.Equal(2048L * 1_048_576, usage?.MemoryLimitBytes);
        Assert.Equal(50L * 1_073_741_824, usage?.DiskLimitBytes);
        Assert.Null(usage?.CpuPercent);
        Assert.Null(usage?.MemoryUsedBytes);
        Assert.Null(usage?.DiskUsedBytes);
        Assert.Null(usage?.BandwidthUsedBytes);
        Assert.Null(usage?.BandwidthLimitBytes);
        Assert.Equal(ProviderHarness.Now, usage?.ReadAt);
    }

    /// <summary>
    /// A suspended droplet reports itself as suspended, although the platform only knows it as off.
    /// </summary>
    [Fact]
    public async Task Usage_SuspendedDroplet_ReportsSuspended()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142", "off");
        droplet.Tags.Add("hostpanel-suspended");

        var result = await Harness.Provider.GetServerUsageAsync(ProviderHarness.On(droplet), CancellationToken.None);

        Assert.Equal(VirtualServerPowerState.Suspended, result.Value?.State);
    }

    /// <summary>
    /// The usage of a droplet the platform does not hold is NotFound.
    /// </summary>
    [Fact]
    public async Task Usage_MissingDroplet_IsNotFound()
    {
        var result = await Harness.Provider.GetServerUsageAsync(ProviderHarness.OnUnknown(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
    }

    /// <summary>
    /// DigitalOcean offers no console over its API: the answer is NotSupported and nothing is sent.
    /// </summary>
    [Fact]
    public async Task Console_IsNotSupportedAndSendsNothing()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");

        var result = await Harness.Provider.CreateConsoleSessionAsync(
            ProviderHarness.On(droplet),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotSupported, result.Outcome);
        Assert.Empty(Harness.Cloud.Requests);
    }

    /// <summary>
    /// The image list holds the public distribution images that can be installed, each once, named by distribution and
    /// version, and asks the platform for distributions only.
    /// </summary>
    [Fact]
    public async Task ListImages_GivesTheInstallableImagesOnce()
    {
        var result = await Harness.Provider.ListImagesAsync(
            new VirtualServerCatalogContext(ProviderHarness.Server()),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        var images = result.Value ?? [];
        Assert.Equal(["ubuntu-24-04-x64", "debian-12-x64"], images.Select(image => image.Id).ToArray());
        Assert.Equal(["Ubuntu 24.04 (LTS) x64", "Debian 12 x64"], images.Select(image => image.Name).ToArray());
        var request = Harness.Cloud.Requests.Single();
        Assert.Equal("distribution", request.Query["type"]);
        Assert.Equal("200", request.Query["per_page"]);
    }

    /// <summary>
    /// The plan list holds the sizes that can be ordered, named by their slug, with their figures in bytes, and leaves
    /// out a size the platform no longer sells.
    /// </summary>
    [Fact]
    public async Task ListPlans_GivesTheOrderableSizes()
    {
        var result = await Harness.Provider.ListPlansAsync(
            new VirtualServerCatalogContext(ProviderHarness.Server()),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        var plans = result.Value ?? [];
        Assert.Equal(
            ["s-1vcpu-1gb", "s-1vcpu-2gb", "s-2vcpu-4gb", "s-4vcpu-8gb"],
            plans.Select(plan => plan.Name).ToArray());
        var plan = plans.Single(candidate => candidate.Name == "s-2vcpu-4gb");
        Assert.Equal(2, plan.CpuCores);
        Assert.Equal(4096L * 1_048_576, plan.MemoryBytes);
        Assert.Equal(80L * 1_073_741_824, plan.DiskBytes);
    }

    /// <summary>
    /// A droplet of the listing carries its reference, its name, its status and its plan.
    /// </summary>
    [Fact]
    public async Task ListServers_MapsEachDroplet()
    {
        var running = Harness.Cloud.AddDroplet("web-0142");
        var suspended = Harness.Cloud.AddDroplet("blog-0203", "off", sizeSlug: "s-2vcpu-4gb");
        suspended.Tags.Add("hostpanel-suspended");

        var result = await Harness.Provider.ListServersAsync(List(null), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Null(result.NextCursor);
        var first = result.Accounts[0];
        var second = result.Accounts[1];
        Assert.Equal(running.Id.ToString(CultureInfo.InvariantCulture), first.ProvisioningRef);
        Assert.Equal("web-0142", first.Domain);
        Assert.Equal(PanelAccountStatus.Active, first.Status);
        Assert.Equal("s-1vcpu-2gb", first.PackageName);
        Assert.Equal(suspended.Id.ToString(CultureInfo.InvariantCulture), second.ProvisioningRef);
        Assert.Equal("blog-0203", second.Domain);
        Assert.Equal(PanelAccountStatus.Suspended, second.Status);
        Assert.Equal("s-2vcpu-4gb", second.PackageName);
    }

    /// <summary>
    /// A listing is read in pages of two hundred, and the cursor of a page is the number of the next one.
    /// </summary>
    [Fact]
    public async Task ListServers_ManyDroplets_ArePagedByTwoHundred()
    {
        for (var index = 0; index < 450; index++)
        {
            Harness.Cloud.AddDroplet($"srv-{index}");
        }

        var first = await Harness.Provider.ListServersAsync(List(null), CancellationToken.None);
        var second = await Harness.Provider.ListServersAsync(List(first.NextCursor), CancellationToken.None);
        var third = await Harness.Provider.ListServersAsync(List(second.NextCursor), CancellationToken.None);

        Assert.Equal((200, "2"), (first.Accounts.Count, first.NextCursor));
        Assert.Equal((200, "3"), (second.Accounts.Count, second.NextCursor));
        Assert.Equal((50, (string?)null), (third.Accounts.Count, third.NextCursor));
        Assert.All(Harness.Cloud.Requests, request => Assert.Equal("200", request.Query["per_page"]));
        Assert.Equal(["1", "2", "3"], Harness.Cloud.Requests.Select(request => request.Query["page"]).ToArray());
    }

    /// <summary>
    /// A cursor this plugin did not issue is refused instead of being sent to the platform.
    /// </summary>
    /// <param name="cursor">The cursor.</param>
    [Theory]
    [InlineData("abc")]
    [InlineData("0")]
    [InlineData("-3")]
    [InlineData(" 2")]
    [InlineData("2.5")]
    [InlineData("")]
    public async Task ListServers_CursorNotIssuedByThePlugin_IsRefused(string cursor)
    {
        await Assert.ThrowsAsync<ArgumentException>(
            () => Harness.Provider.ListServersAsync(List(cursor), CancellationToken.None));
        Assert.Empty(Harness.Cloud.Requests);
    }

    /// <summary>
    /// The connection test connects with the number of droplets and no version, because DigitalOcean reports none.
    /// </summary>
    [Fact]
    public async Task TestConnection_ValidToken_ConnectsWithTheCount()
    {
        Harness.Cloud.AddDroplet("web-0142");
        Harness.Cloud.AddDroplet("web-0143");

        var result = await Harness.Provider.TestServerConnectionAsync(
            new PanelTestConnectionContext(ProviderHarness.Server()),
            CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.Connected, result.Outcome);
        Assert.Equal(2, result.AccountCount);
        Assert.Null(result.Version);
        Assert.Equal("1", Assert.Single(Harness.Cloud.Requests).Query["per_page"]);
    }

    /// <summary>
    /// A token the platform refuses is AuthenticationFailed.
    /// </summary>
    [Fact]
    public async Task TestConnection_RejectedToken_IsAuthenticationFailed()
    {
        var result = await Harness.Provider.TestServerConnectionAsync(
            new PanelTestConnectionContext(ProviderHarness.Server("wrong-token")),
            CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.AuthenticationFailed, result.Outcome);
    }

    /// <summary>
    /// A rate limit and a server error are Unreachable, not a thrown exception and not a refusal of the token.
    /// </summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="id">The error id.</param>
    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests, "too_many_requests")]
    [InlineData(HttpStatusCode.InternalServerError, "server_error")]
    [InlineData(HttpStatusCode.NotFound, "route_not_found")]
    public async Task TestConnection_TransientAnswer_IsUnreachable(HttpStatusCode status, string id)
    {
        Harness.Cloud.Override = _ => FakeDigitalOcean.Error(status, id);

        var result = await Harness.Provider.TestServerConnectionAsync(
            new PanelTestConnectionContext(ProviderHarness.Server()),
            CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.Unreachable, result.Outcome);
    }

    /// <summary>
    /// A platform that cannot be reached is Unreachable.
    /// </summary>
    [Fact]
    public async Task TestConnection_PlatformDown_IsUnreachable()
    {
        var provider = new DigitalOceanProvisioningProvider(
            ProviderHarness.Settings(ProviderHarness.Region),
            Harness.Log,
            new FakePanelTransport(new UnreachablePlatform()),
            Harness.Clock);

        var result = await provider.TestServerConnectionAsync(
            new PanelTestConnectionContext(ProviderHarness.Server()),
            CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.Unreachable, result.Outcome);
    }

    /// <summary>
    /// A cancelled test is not turned into an answer: the cancellation passes on.
    /// </summary>
    [Fact]
    public async Task TestConnection_Cancelled_PropagatesTheCancellation()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Harness.Provider.TestServerConnectionAsync(
                new PanelTestConnectionContext(ProviderHarness.Server()),
                cancelled.Token));
    }
}
