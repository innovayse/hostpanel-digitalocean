using System.Globalization;
using System.Net;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Enums;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Tests.Application;

/// <summary>
/// The firewall rules of a droplet, kept as one cloud firewall named for the service: what is created, replaced and
/// deleted, what is refused before anything is sent, what is read back, and that a firewall of the customer is never
/// touched.
/// </summary>
public sealed class DigitalOceanFirewallTests
{
    /// <summary>
    /// The key the plugin marks the sample service under once it made a firewall for it.
    /// </summary>
    private const string FirewallKey = "firewall:42";

    /// <summary>
    /// The name of the firewall of the sample service.
    /// </summary>
    private const string FirewallName = "hostpanel-42";

    /// <summary>
    /// Gets the harness the test runs on.
    /// </summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>
    /// Builds an inbound rule that allows.
    /// </summary>
    /// <param name="protocol">The protocol.</param>
    /// <param name="port">The port, or <see langword="null"/>.</param>
    /// <param name="address">The address, or <see langword="null"/> for any.</param>
    /// <returns>The rule.</returns>
    private static VirtualServerFirewallRule Allow(
        VirtualServerFirewallProtocol protocol,
        int? port = null,
        string? address = null)
    {
        return new VirtualServerFirewallRule(
            VirtualServerFirewallDirection.Inbound,
            VirtualServerFirewallAction.Allow,
            protocol,
            port,
            null,
            address,
            null);
    }

    /// <summary>
    /// Builds the request that sets the rules of a droplet.
    /// </summary>
    /// <param name="droplet">The droplet.</param>
    /// <param name="rules">The whole set of rules.</param>
    /// <returns>The context.</returns>
    private static VirtualServerFirewallContext Set(FakeDroplet droplet, params VirtualServerFirewallRule[] rules)
    {
        var context = ProviderHarness.On(droplet);
        return new VirtualServerFirewallContext(context.Server, context.Service, rules);
    }

    /// <summary>
    /// Adds a firewall of another owner, or one the plugin did not make, to the account.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="dropletIds">The droplets it is applied to.</param>
    /// <param name="rule">The only inbound rule, as JSON.</param>
    /// <returns>The firewall.</returns>
    private FakeFirewall AddFirewall(string name, long[] dropletIds, string rule)
    {
        var firewall = new FakeFirewall
        {
            Id = Guid.NewGuid().ToString("D"),
            Name = name,
            DropletIds = [.. dropletIds],
            InboundRules = [JsonDocument.Parse(rule).RootElement.Clone()],
            OutboundRules = [JsonDocument.Parse(rule).RootElement.Clone()],
        };
        Harness.Cloud.Firewalls[firewall.Id] = firewall;
        return firewall;
    }

    /// <summary>
    /// Counts the requests of a method to the firewalls.
    /// </summary>
    /// <param name="method">The method.</param>
    /// <returns>How many were sent.</returns>
    private int FirewallCalls(HttpMethod method)
    {
        return Harness.Cloud.Requests.Count(
            request => request.Method == method
                && request.Path.StartsWith("/v2/firewalls", StringComparison.Ordinal));
    }

    /// <summary>
    /// A new set creates one firewall named for the service, applied to the droplet only, with the rules as sources and
    /// destinations, and the plugin remembers it made one.
    /// </summary>
    [Fact]
    public async Task Set_NewSet_CreatesOneFirewallForTheDroplet()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");

        var result = await Harness.Provider.SetFirewallRulesAsync(
            Set(droplet, Allow(VirtualServerFirewallProtocol.Tcp, 22, "192.0.2.0/24")),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        var firewall = Assert.Single(Harness.Cloud.Firewalls.Values);
        Assert.Equal(FirewallName, firewall.Name);
        Assert.Equal([droplet.Id], firewall.DropletIds.ToArray());
        var inbound = Assert.Single(firewall.InboundRules);
        Assert.Equal("tcp", inbound.GetProperty("protocol").GetString());
        Assert.Equal("22", inbound.GetProperty("ports").GetString());
        Assert.Equal(
            "192.0.2.0/24",
            Assert.Single(inbound.GetProperty("sources").GetProperty("addresses").EnumerateArray()).GetString());
        Assert.False(inbound.TryGetProperty("destinations", out _));
        Assert.Equal(3, firewall.OutboundRules.Count);
        Assert.True(firewall.OutboundRules[0].TryGetProperty("destinations", out _));
        Assert.False(firewall.OutboundRules[0].TryGetProperty("sources", out _));
        Assert.NotNull(await Harness.Store.GetAsync(FirewallKey, CancellationToken.None));
    }

    /// <summary>
    /// A repeated set creates the firewall once and then answers already applied without a change.
    /// </summary>
    [Fact]
    public async Task Set_Repeated_PassesTheContractAndCreatesOnce()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");

        var first = await VirtualServerContract.AssertSetFirewallRulesIsIdempotentAsync(
            Harness.Provider,
            Set(droplet, Allow(VirtualServerFirewallProtocol.Tcp, 22), Allow(VirtualServerFirewallProtocol.Tcp, 443)),
            3,
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.Equal(1, FirewallCalls(HttpMethod.Post));
        Assert.Equal(0, FirewallCalls(HttpMethod.Put));
    }

    /// <summary>
    /// A different set replaces the description of the same firewall.
    /// </summary>
    [Fact]
    public async Task Set_ChangedSet_ReplacesTheRulesOfTheSameFirewall()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        await Harness.Provider.SetFirewallRulesAsync(
            Set(droplet, Allow(VirtualServerFirewallProtocol.Tcp, 22)),
            CancellationToken.None);
        var id = Assert.Single(Harness.Cloud.Firewalls.Keys);

        var result = await Harness.Provider.SetFirewallRulesAsync(
            Set(droplet, Allow(VirtualServerFirewallProtocol.Tcp, 2222)),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(1, FirewallCalls(HttpMethod.Put));
        var firewall = Harness.Cloud.Firewalls[id];
        Assert.Equal("2222", Assert.Single(firewall.InboundRules).GetProperty("ports").GetString());
        Assert.Equal([droplet.Id], firewall.DropletIds.ToArray());
    }

    /// <summary>
    /// An empty set deletes the firewall, because a firewall with no rule would drop all traffic, and a repeat is
    /// already applied.
    /// </summary>
    [Fact]
    public async Task Set_EmptySet_DeletesTheFirewallAndARepeatIsAlreadyApplied()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        await Harness.Provider.SetFirewallRulesAsync(
            Set(droplet, Allow(VirtualServerFirewallProtocol.Tcp, 22)),
            CancellationToken.None);

        var first = await Harness.Provider.SetFirewallRulesAsync(Set(droplet), CancellationToken.None);
        var second = await Harness.Provider.SetFirewallRulesAsync(Set(droplet), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.Equal(PanelOperationOutcome.AlreadyApplied, second.Outcome);
        Assert.Empty(Harness.Cloud.Firewalls);
        Assert.Equal(1, FirewallCalls(HttpMethod.Post));
        Assert.Null(await Harness.Store.GetAsync(FirewallKey, CancellationToken.None));
    }

    /// <summary>
    /// A rule that denies, a rule for any protocol and a rule with invalid ports are refused before anything is sent.
    /// </summary>
    /// <param name="action">The action of the rule.</param>
    /// <param name="protocol">The protocol of the rule.</param>
    /// <param name="port">The port of the rule.</param>
    [Theory]
    [InlineData(VirtualServerFirewallAction.Deny, VirtualServerFirewallProtocol.Tcp, 22)]
    [InlineData(VirtualServerFirewallAction.Allow, VirtualServerFirewallProtocol.Any, null)]
    [InlineData(VirtualServerFirewallAction.Allow, VirtualServerFirewallProtocol.Icmp, 8)]
    [InlineData(VirtualServerFirewallAction.Allow, VirtualServerFirewallProtocol.Tcp, 70000)]
    public async Task Set_RuleThatCannotBeCarriedOut_IsRefusedWithoutARequest(
        VirtualServerFirewallAction action,
        VirtualServerFirewallProtocol protocol,
        int? port)
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        var rule = new VirtualServerFirewallRule(
            VirtualServerFirewallDirection.Inbound,
            action,
            protocol,
            port,
            null,
            null,
            null);

        var result = await Harness.Provider.SetFirewallRulesAsync(Set(droplet, rule), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.Empty(Harness.Cloud.Requests);
    }

    /// <summary>
    /// A firewall of the customer, and one of our name that does not hold the droplet, are never read as ours, changed
    /// or deleted: the plugin makes its own.
    /// </summary>
    [Fact]
    public async Task Set_FirewallsOfOtherOwners_AreNeverTouched()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        const string rule = """{"protocol":"tcp","ports":"22","sources":{"tags":["admins"]}}""";
        var customers = AddFirewall("customer-firewall", [droplet.Id], rule);
        var elsewhere = AddFirewall(FirewallName, [999], rule);

        var result = await Harness.Provider.SetFirewallRulesAsync(
            Set(droplet, Allow(VirtualServerFirewallProtocol.Tcp, 22)),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(3, Harness.Cloud.Firewalls.Count);
        Assert.Equal(1, FirewallCalls(HttpMethod.Post));
        Assert.Equal(0, FirewallCalls(HttpMethod.Put));
        Assert.Equal(0, FirewallCalls(HttpMethod.Delete));
        Assert.Equal([droplet.Id], Harness.Cloud.Firewalls[customers.Id].DropletIds.ToArray());
        Assert.Equal([999L], Harness.Cloud.Firewalls[elsewhere.Id].DropletIds.ToArray());
    }

    /// <summary>
    /// A droplet the platform does not hold is not found.
    /// </summary>
    [Fact]
    public async Task Set_UnknownDroplet_IsNotFound()
    {
        var context = ProviderHarness.OnUnknown();

        var result = await Harness.Provider.SetFirewallRulesAsync(
            new VirtualServerFirewallContext(
                context.Server,
                context.Service,
                [Allow(VirtualServerFirewallProtocol.Tcp, 22)]),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
    }

    /// <summary>
    /// A token that may not manage firewalls is a refusal, not an exception.
    /// </summary>
    [Fact]
    public async Task Set_TokenMayNotManageFirewalls_IsRefusedWithAccessDenied()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        Harness.Cloud.Override = request => request.Path.StartsWith("/v2/firewalls", StringComparison.Ordinal)
            ? FakeDigitalOcean.Error(HttpStatusCode.Forbidden, "forbidden")
            : null;

        var result = await Harness.Provider.SetFirewallRulesAsync(
            Set(droplet, Allow(VirtualServerFirewallProtocol.Tcp, 22)),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
    }

    /// <summary>
    /// A create the platform refuses for good is a refusal.
    /// </summary>
    [Fact]
    public async Task Set_CreateRejected_IsRefusedAsOther()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        Harness.Cloud.Override = request => request.Method == HttpMethod.Post
            ? FakeDigitalOcean.Error(HttpStatusCode.UnprocessableEntity, "unprocessable_entity")
            : null;

        var result = await Harness.Provider.SetFirewallRulesAsync(
            Set(droplet, Allow(VirtualServerFirewallProtocol.Tcp, 22)),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.Null(await Harness.Store.GetAsync(FirewallKey, CancellationToken.None));
    }

    /// <summary>
    /// A firewall of ours that holds a rule the plugin cannot describe is replaced by the set the host sends.
    /// </summary>
    [Fact]
    public async Task Set_FirewallWithARuleThePluginCannotDescribe_IsReplaced()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        var firewall = AddFirewall(
            FirewallName,
            [droplet.Id],
            """{"protocol":"tcp","ports":"22","sources":{"tags":["admins"]}}""");

        var result = await Harness.Provider.SetFirewallRulesAsync(
            Set(droplet, Allow(VirtualServerFirewallProtocol.Tcp, 22)),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(1, FirewallCalls(HttpMethod.Put));
        Assert.True(Harness.Cloud.Firewalls[firewall.Id].InboundRules[0].GetProperty("sources")
            .TryGetProperty("addresses", out _));
    }

    /// <summary>
    /// The rules read back are the rules that were set, in the host's words, and pass the contract check of the SDK.
    /// </summary>
    [Fact]
    public async Task Get_AfterASet_ReadsBackTheRulesAsTheyWereSet()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        VirtualServerFirewallRule[] written =
        [
            Allow(VirtualServerFirewallProtocol.Tcp, 22),
            Allow(VirtualServerFirewallProtocol.Tcp, 8000, "10.0.0.0/8") with { PortTo = 8100 },
            Allow(VirtualServerFirewallProtocol.Icmp),
        ];
        await Harness.Provider.SetFirewallRulesAsync(Set(droplet, written), CancellationToken.None);

        var read = await VirtualServerContract.AssertFirewallRulesAreWellFormedAsync(
            Harness.Provider,
            ProviderHarness.On(droplet),
            CancellationToken.None);

        Assert.Equal(written, read.ToArray());
    }

    /// <summary>
    /// A droplet with no firewall of ours has no rules.
    /// </summary>
    [Fact]
    public async Task Get_NoFirewall_IsEmpty()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");

        var result = await Harness.Provider.GetFirewallRulesAsync(ProviderHarness.On(droplet), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Empty(result.Value ?? throw new InvalidOperationException("The answer has no list."));
    }

    /// <summary>
    /// A droplet the platform does not hold has no rules to read.
    /// </summary>
    [Fact]
    public async Task Get_UnknownDroplet_IsNotFound()
    {
        var result = await Harness.Provider.GetFirewallRulesAsync(ProviderHarness.OnUnknown(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
    }

    /// <summary>
    /// A firewall of ours with a rule the plugin cannot describe is thrown, never read as a firewall with fewer rules.
    /// </summary>
    [Fact]
    public async Task Get_FirewallWithARuleThePluginCannotDescribe_IsThrown()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        AddFirewall(
            FirewallName,
            [droplet.Id],
            """{"protocol":"tcp","ports":"22","action":"deny","sources":{"addresses":["0.0.0.0/0"]}}""");

        var exception = await Assert.ThrowsAsync<DigitalOceanApiException>(
            () => Harness.Provider.GetFirewallRulesAsync(ProviderHarness.On(droplet), CancellationToken.None));

        Assert.Equal(DigitalOceanApiFailureKind.InvalidAnswer, exception.Kind);
    }

    /// <summary>
    /// A terminate deletes the firewall of the service and forgets the mark, and leaves the customer's firewalls alone.
    /// </summary>
    [Fact]
    public async Task Terminate_DeletesTheFirewallOfTheService()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        await Harness.Provider.SetFirewallRulesAsync(
            Set(droplet, Allow(VirtualServerFirewallProtocol.Tcp, 22)),
            CancellationToken.None);
        var customers = AddFirewall(
            "customer-firewall",
            [droplet.Id],
            """{"protocol":"tcp","ports":"22","sources":{"addresses":["0.0.0.0/0"]}}""");
        var service = ProviderHarness.Service(droplet.Id.ToString(CultureInfo.InvariantCulture));

        var result = await Harness.Provider.TerminateServerAsync(
            new PanelTerminateContext(ProviderHarness.Server(), service, "cancelled"),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(customers.Id, Assert.Single(Harness.Cloud.Firewalls.Keys));
        Assert.Null(await Harness.Store.GetAsync(FirewallKey, CancellationToken.None));
    }

    /// <summary>
    /// A terminate of a service that never had a firewall of ours makes no call to the firewalls, so a token that may
    /// not manage them is not needed.
    /// </summary>
    [Fact]
    public async Task Terminate_ServiceWithoutAFirewall_MakesNoFirewallCall()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        var service = ProviderHarness.Service(droplet.Id.ToString(CultureInfo.InvariantCulture));

        await Harness.Provider.TerminateServerAsync(
            new PanelTerminateContext(ProviderHarness.Server(), service, "cancelled"),
            CancellationToken.None);

        Assert.Equal(0, FirewallCalls(HttpMethod.Get));
        Assert.Empty(Harness.Cloud.Droplets);
    }

    /// <summary>
    /// A token that may not manage firewalls does not hold a terminate back: the droplet, which bills, is deleted.
    /// </summary>
    [Fact]
    public async Task Terminate_TokenMayNotManageFirewalls_StillDeletesTheDroplet()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        await Harness.Provider.SetFirewallRulesAsync(
            Set(droplet, Allow(VirtualServerFirewallProtocol.Tcp, 22)),
            CancellationToken.None);
        Harness.Cloud.Override = request => request.Path.StartsWith("/v2/firewalls", StringComparison.Ordinal)
            ? FakeDigitalOcean.Error(HttpStatusCode.Forbidden, "forbidden")
            : null;
        var service = ProviderHarness.Service(droplet.Id.ToString(CultureInfo.InvariantCulture));

        var result = await Harness.Provider.TerminateServerAsync(
            new PanelTerminateContext(ProviderHarness.Server(), service, "cancelled"),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Empty(Harness.Cloud.Droplets);
        Assert.Null(await Harness.Store.GetAsync(FirewallKey, CancellationToken.None));
    }
}
