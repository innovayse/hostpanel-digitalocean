using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Enums;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Tests.Domain;

/// <summary>
/// The translation between the firewall rules of the host and the rules of a DigitalOcean cloud firewall, in both
/// directions: what is refused, what is added, and that a set reads back as it was written.
/// </summary>
public sealed class DigitalOceanFirewallRulesTests
{
    /// <summary>
    /// Builds an inbound rule that allows.
    /// </summary>
    /// <param name="protocol">The protocol.</param>
    /// <param name="from">The first port, or <see langword="null"/>.</param>
    /// <param name="to">The last port, or <see langword="null"/>.</param>
    /// <param name="address">The address, or <see langword="null"/> for any.</param>
    /// <returns>The rule.</returns>
    private static VirtualServerFirewallRule Inbound(
        VirtualServerFirewallProtocol protocol,
        int? from = null,
        int? to = null,
        string? address = null)
    {
        return new VirtualServerFirewallRule(
            VirtualServerFirewallDirection.Inbound,
            VirtualServerFirewallAction.Allow,
            protocol,
            from,
            to,
            address,
            null);
    }

    /// <summary>
    /// Builds an outbound rule that allows.
    /// </summary>
    /// <param name="protocol">The protocol.</param>
    /// <param name="from">The first port, or <see langword="null"/>.</param>
    /// <param name="address">The address, or <see langword="null"/> for any.</param>
    /// <returns>The rule.</returns>
    private static VirtualServerFirewallRule Outbound(
        VirtualServerFirewallProtocol protocol,
        int? from = null,
        string? address = null)
    {
        return new VirtualServerFirewallRule(
            VirtualServerFirewallDirection.Outbound,
            VirtualServerFirewallAction.Allow,
            protocol,
            from,
            null,
            address,
            null);
    }

    /// <summary>
    /// Builds the rules of a firewall, which the test expects to be possible.
    /// </summary>
    /// <param name="rules">The rules of the host.</param>
    /// <returns>The rules of the firewall.</returns>
    private static DigitalOceanFirewallRuleSet Build(params VirtualServerFirewallRule[] rules)
    {
        Assert.True(DigitalOceanFirewallRules.TryBuild(rules, out var set));
        return set;
    }

    /// <summary>
    /// An inbound rule with a port and no address becomes a rule on both families of any address, and a set that says
    /// nothing about the outbound traffic gets the rules that allow all of it, so the droplet is not cut off.
    /// </summary>
    [Fact]
    public void TryBuild_InboundOnly_AddsTheRulesThatAllowAllOutboundTraffic()
    {
        var set = Build(Inbound(VirtualServerFirewallProtocol.Tcp, 22));

        var rule = Assert.Single(set.Inbound);
        Assert.Equal(DigitalOceanFirewallProtocol.Tcp, rule.Protocol);
        Assert.Equal("22", rule.Ports);
        Assert.Equal(["0.0.0.0/0", "::/0"], rule.Addresses.ToArray());
        Assert.Equal(
            [DigitalOceanFirewallProtocol.Tcp, DigitalOceanFirewallProtocol.Udp, DigitalOceanFirewallProtocol.Icmp],
            set.Outbound.Select(outbound => outbound.Protocol).ToArray());
        Assert.All(set.Outbound, outbound => Assert.Equal("0", outbound.Ports));
        Assert.All(set.Outbound, outbound => Assert.Equal(["0.0.0.0/0", "::/0"], outbound.Addresses.ToArray()));
    }

    /// <summary>
    /// A set that only restricts the outbound traffic gets the rules that allow all inbound traffic, so the droplet is
    /// not locked out, and it reads back as it was written, without them.
    /// </summary>
    [Fact]
    public void TryBuild_OutboundOnly_AddsTheRulesThatAllowAllInboundTraffic()
    {
        VirtualServerFirewallRule[] written = [Outbound(VirtualServerFirewallProtocol.Tcp, 443, "192.0.2.0/24")];

        var set = Build(written);

        Assert.Equal(
            [DigitalOceanFirewallProtocol.Tcp, DigitalOceanFirewallProtocol.Udp, DigitalOceanFirewallProtocol.Icmp],
            set.Inbound.Select(inbound => inbound.Protocol).ToArray());
        Assert.All(set.Inbound, inbound => Assert.Equal("0", inbound.Ports));
        Assert.All(set.Inbound, inbound => Assert.Equal(["0.0.0.0/0", "::/0"], inbound.Addresses.ToArray()));
        Assert.Equal("443", Assert.Single(set.Outbound).Ports);
        Assert.Equal(written, DigitalOceanFirewallRules.ToHost(set));
    }

    /// <summary>
    /// A rule with a description is refused, because a cloud firewall rule has no place for it.
    /// </summary>
    [Fact]
    public void TryBuild_RuleWithDescription_RefusesTheSet()
    {
        var rule = Inbound(VirtualServerFirewallProtocol.Tcp, 22) with { Description = "ssh for the office" };

        Assert.False(DigitalOceanFirewallRules.TryBuild([rule], out _));
    }

    /// <summary>
    /// A set that names its own outbound rules gets none added.
    /// </summary>
    [Fact]
    public void TryBuild_OutboundRulesGiven_AddsNothing()
    {
        var set = Build(
            Inbound(VirtualServerFirewallProtocol.Tcp, 22),
            Outbound(VirtualServerFirewallProtocol.Tcp, 443, "192.0.2.0/24"));

        var rule = Assert.Single(set.Outbound);
        Assert.Equal("443", rule.Ports);
        Assert.Equal(["192.0.2.0/24"], rule.Addresses.ToArray());
    }

    /// <summary>
    /// An empty set is empty, so the caller deletes the firewall instead of making one that drops everything.
    /// </summary>
    [Fact]
    public void TryBuild_NoRules_IsAnEmptySet()
    {
        var set = Build();

        Assert.True(set.IsEmpty);
    }

    /// <summary>
    /// Ports are worded as the platform words them: a single port, a range, and <c>0</c> for every port, which is also
    /// what ICMP has.
    /// </summary>
    [Fact]
    public void TryBuild_Ports_AreWordedForThePlatform()
    {
        var set = Build(
            Inbound(VirtualServerFirewallProtocol.Tcp, 8000, 8100),
            Inbound(VirtualServerFirewallProtocol.Udp, 53, 53),
            Inbound(VirtualServerFirewallProtocol.Tcp),
            Inbound(VirtualServerFirewallProtocol.Icmp));

        Assert.Equal(["8000-8100", "53", "0", "0"], set.Inbound.Select(rule => rule.Ports).ToArray());
    }

    /// <summary>
    /// An address is kept in its canonical form, a network with its prefix.
    /// </summary>
    [Fact]
    public void TryBuild_Addresses_AreKeptInTheirCanonicalForm()
    {
        var set = Build(
            Inbound(VirtualServerFirewallProtocol.Tcp, 22, null, " 10.0.0.0/8 "),
            Inbound(VirtualServerFirewallProtocol.Tcp, 22, null, "2001:DB8::1"),
            Inbound(VirtualServerFirewallProtocol.Tcp, 22, null, "2001:db8::/32"),
            Inbound(VirtualServerFirewallProtocol.Tcp, 22, null, "192.0.2.7"));

        Assert.Equal(
            ["10.0.0.0/8", "2001:db8::1", "2001:db8::/32", "192.0.2.7"],
            set.Inbound.Select(rule => Assert.Single(rule.Addresses)).ToArray());
    }

    /// <summary>
    /// A rule that denies, a rule for any protocol and a rule with ports or an address that are not valid cannot be
    /// carried out, and the whole set is refused.
    /// </summary>
    /// <param name="action">The action of the rule.</param>
    /// <param name="protocol">The protocol of the rule.</param>
    /// <param name="from">The first port.</param>
    /// <param name="to">The last port.</param>
    /// <param name="address">The address.</param>
    [Theory]
    [InlineData(VirtualServerFirewallAction.Deny, VirtualServerFirewallProtocol.Tcp, 22, null, null)]
    [InlineData(VirtualServerFirewallAction.Allow, VirtualServerFirewallProtocol.Any, null, null, null)]
    [InlineData(VirtualServerFirewallAction.Allow, VirtualServerFirewallProtocol.Icmp, 8, null, null)]
    [InlineData(VirtualServerFirewallAction.Allow, VirtualServerFirewallProtocol.Tcp, 0, null, null)]
    [InlineData(VirtualServerFirewallAction.Allow, VirtualServerFirewallProtocol.Tcp, 65536, null, null)]
    [InlineData(VirtualServerFirewallAction.Allow, VirtualServerFirewallProtocol.Tcp, 90, 80, null)]
    [InlineData(VirtualServerFirewallAction.Allow, VirtualServerFirewallProtocol.Tcp, null, 80, null)]
    [InlineData(VirtualServerFirewallAction.Allow, VirtualServerFirewallProtocol.Tcp, 22, null, "not-an-address")]
    [InlineData(VirtualServerFirewallAction.Allow, VirtualServerFirewallProtocol.Tcp, 22, null, "1.2.3")]
    [InlineData(VirtualServerFirewallAction.Allow, VirtualServerFirewallProtocol.Tcp, 22, null, "10.0.0.0/33")]
    [InlineData(VirtualServerFirewallAction.Allow, VirtualServerFirewallProtocol.Tcp, 22, null, "::1/129")]
    [InlineData(VirtualServerFirewallAction.Allow, VirtualServerFirewallProtocol.Tcp, 22, null, "10.0.0.1/8/8")]
    [InlineData(VirtualServerFirewallAction.Allow, VirtualServerFirewallProtocol.Tcp, 22, null, "fe80::1%eth0")]
    [InlineData(VirtualServerFirewallAction.Allow, VirtualServerFirewallProtocol.Tcp, 22, null, "10.0.0.0/-1")]
    public void TryBuild_RuleThatCannotBeCarriedOut_RefusesTheSet(
        VirtualServerFirewallAction action,
        VirtualServerFirewallProtocol protocol,
        int? from,
        int? to,
        string? address)
    {
        var rules = new[]
        {
            Inbound(VirtualServerFirewallProtocol.Tcp, 80),
            new VirtualServerFirewallRule(
                VirtualServerFirewallDirection.Inbound,
                action,
                protocol,
                from,
                to,
                address,
                null),
        };

        Assert.False(DigitalOceanFirewallRules.TryBuild(rules, out _));
    }

    /// <summary>
    /// A set reads back as it was written: the rules the plugin added to keep the outbound traffic open are hidden, and
    /// a rule on any address is one rule again.
    /// </summary>
    [Fact]
    public void ToHost_WrittenSet_ReadsBackAsItWas()
    {
        VirtualServerFirewallRule[] written =
        [
            Inbound(VirtualServerFirewallProtocol.Tcp, 22),
            Inbound(VirtualServerFirewallProtocol.Tcp, 8000, 8100, "10.0.0.0/8"),
            Inbound(VirtualServerFirewallProtocol.Udp),
            Inbound(VirtualServerFirewallProtocol.Icmp),
        ];

        var read = DigitalOceanFirewallRules.ToHost(Build(written));

        Assert.Equal(written, read);
    }

    /// <summary>
    /// A set with its own outbound rules reads back with them, inbound first.
    /// </summary>
    [Fact]
    public void ToHost_OutboundRules_AreKept()
    {
        VirtualServerFirewallRule[] written =
        [
            Inbound(VirtualServerFirewallProtocol.Tcp, 22),
            Outbound(VirtualServerFirewallProtocol.Tcp, 443, "192.0.2.0/24"),
        ];

        Assert.Equal(written, DigitalOceanFirewallRules.ToHost(Build(written)));
    }

    /// <summary>
    /// A rule with several addresses is read as one rule for each, and a rule on one network that holds every address
    /// of a family stays that network.
    /// </summary>
    [Fact]
    public void ToHost_RuleWithSeveralAddresses_IsOneRuleForEach()
    {
        var set = new DigitalOceanFirewallRuleSet(
            [
                new DigitalOceanFirewallRule(DigitalOceanFirewallProtocol.Tcp, "22", ["192.0.2.1", "192.0.2.2"]),
                new DigitalOceanFirewallRule(DigitalOceanFirewallProtocol.Tcp, "80", ["0.0.0.0/0"]),
            ],
            []);

        var read = DigitalOceanFirewallRules.ToHost(set);

        var expected = new string?[] { "192.0.2.1", "192.0.2.2", "0.0.0.0/0" };

        Assert.Equal(expected, read.Select(rule => rule.Address).ToArray());
    }

    /// <summary>
    /// A firewall whose ports the plugin cannot read is thrown, never guessed.
    /// </summary>
    /// <param name="ports">The ports the platform reported.</param>
    [Theory]
    [InlineData("all")]
    [InlineData("80-90-100")]
    [InlineData("70000")]
    [InlineData("")]
    public void ToHost_UnreadablePorts_IsThrown(string ports)
    {
        var set = new DigitalOceanFirewallRuleSet(
            [new DigitalOceanFirewallRule(DigitalOceanFirewallProtocol.Tcp, ports, ["0.0.0.0/0"])],
            []);

        var exception = Assert.Throws<DigitalOceanApiException>(() => DigitalOceanFirewallRules.ToHost(set));

        Assert.Equal(DigitalOceanApiFailureKind.InvalidAnswer, exception.Kind);
    }

    /// <summary>
    /// Two sets are the same when their rules are the same in the same order, whatever the case of an address.
    /// </summary>
    [Fact]
    public void IsSameAs_SameRulesInTheSameOrder_IsTrueAndAChangeIsFalse()
    {
        var first = Build(Inbound(VirtualServerFirewallProtocol.Tcp, 22, null, "2001:db8::1"));
        var same = new DigitalOceanFirewallRuleSet(
            [new DigitalOceanFirewallRule(DigitalOceanFirewallProtocol.Tcp, "22", ["2001:DB8::1"])],
            first.Outbound);
        var other = Build(Inbound(VirtualServerFirewallProtocol.Tcp, 23, null, "2001:db8::1"));

        Assert.True(first.IsSameAs(same));
        Assert.False(first.IsSameAs(other));
        Assert.False(first.IsSameAs(new DigitalOceanFirewallRuleSet(first.Inbound, [])));
    }
}
