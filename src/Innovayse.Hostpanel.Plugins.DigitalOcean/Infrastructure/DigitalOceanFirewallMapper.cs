using System.Globalization;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Enums;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Dtos;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure;

/// <summary>
/// The one place the cloud firewalls of the platform's JSON become Domain types and back. Only a firewall that bears
/// the name the plugin asked for is mapped, because the account's other firewalls belong to the customer and may hold
/// rules the plugin cannot describe. A rule of a firewall that bears the name, which the plugin cannot describe
/// (another kind of selector, an action that is not allow, a word it does not know), makes the rules of that firewall
/// unknown, which is not the same as empty: the caller replaces them or refuses to describe them.
/// </summary>
internal static class DigitalOceanFirewallMapper
{
    /// <summary>
    /// Maps a page of firewalls, keeping the ones that bear a name.
    /// </summary>
    /// <param name="wire">The answer.</param>
    /// <param name="page">The number of the page the answer is for.</param>
    /// <param name="name">The name the firewalls must bear.</param>
    /// <returns>The page, holding the firewalls with that name whose id is a UUID.</returns>
    public static DigitalOceanPage<DigitalOceanFirewall> ToPage(DigitalOceanFirewallsWire wire, int page, string name)
    {
        var firewalls = (wire.Firewalls ?? [])
            .Where(firewall => firewall.Name == name)
            .Select(ToFirewall)
            .OfType<DigitalOceanFirewall>()
            .ToList();
        return new DigitalOceanPage<DigitalOceanFirewall>(
            firewalls,
            DigitalOceanWireMapper.NextPage(wire.Links, page),
            wire.Meta?.Total);
    }

    /// <summary>
    /// Builds the body of a create or a replace: the firewall holds the rules and one droplet, and no tag.
    /// </summary>
    /// <param name="name">The name of the firewall.</param>
    /// <param name="dropletId">The platform's id of the droplet the firewall is applied to.</param>
    /// <param name="rules">The rules.</param>
    /// <returns>The body.</returns>
    public static DigitalOceanFirewallBodyWire ToBody(string name, long dropletId, DigitalOceanFirewallRuleSet rules)
    {
        return new DigitalOceanFirewallBodyWire(
            name,
            rules.Inbound.Select(rule => ToWire(rule, true)).ToList(),
            rules.Outbound.Select(rule => ToWire(rule, false)).ToList(),
            [dropletId],
            []);
    }

    /// <summary>
    /// Maps a firewall.
    /// </summary>
    /// <param name="wire">The firewall.</param>
    /// <returns>The firewall, or <see langword="null"/> for one whose id is not a UUID or that names no name.</returns>
    private static DigitalOceanFirewall? ToFirewall(DigitalOceanFirewallWire wire)
    {
        if (!Guid.TryParseExact(wire.Id, "D", out var id) || string.IsNullOrEmpty(wire.Name))
        {
            return null;
        }

        return new DigitalOceanFirewall(
            id.ToString("D", CultureInfo.InvariantCulture),
            wire.Name,
            wire.DropletIds ?? [],
            ToRuleSet(wire));
    }

    /// <summary>
    /// Maps the rules of a firewall.
    /// </summary>
    /// <param name="wire">The firewall.</param>
    /// <returns>The rules, or <see langword="null"/> when one of them cannot be described.</returns>
    private static DigitalOceanFirewallRuleSet? ToRuleSet(DigitalOceanFirewallWire wire)
    {
        var inbound = (wire.InboundRules ?? []).Select(rule => ToRule(rule, rule.Sources)).ToList();
        var outbound = (wire.OutboundRules ?? []).Select(rule => ToRule(rule, rule.Destinations)).ToList();
        if (inbound.Contains(null) || outbound.Contains(null))
        {
            return null;
        }

        return new DigitalOceanFirewallRuleSet(
            inbound.OfType<DigitalOceanFirewallRule>().ToList(),
            outbound.OfType<DigitalOceanFirewallRule>().ToList());
    }

    /// <summary>
    /// Maps one rule.
    /// </summary>
    /// <param name="wire">The rule.</param>
    /// <param name="other">The other side of the rule: its sources or its destinations.</param>
    /// <returns>
    /// The rule, or <see langword="null"/> when it names a selector other than addresses, an action that is not
    /// allow, a protocol the plugin does not know, no ports or no address.
    /// </returns>
    private static DigitalOceanFirewallRule? ToRule(
        DigitalOceanFirewallRuleWire wire,
        DigitalOceanFirewallEndpointWire? other)
    {
        var protocol = wire.Protocol switch
        {
            DigitalOceanFirewallWords.Tcp => DigitalOceanFirewallProtocol.Tcp,
            DigitalOceanFirewallWords.Udp => DigitalOceanFirewallProtocol.Udp,
            DigitalOceanFirewallWords.Icmp => DigitalOceanFirewallProtocol.Icmp,
            _ => (DigitalOceanFirewallProtocol?)null,
        };
        var allowed = wire.Action is null || wire.Action == DigitalOceanFirewallWords.Allow;
        var addressesOnly = other is
        {
            Addresses.Count: > 0,
            Tags: null or { Count: 0 },
            LoadBalancerUids: null or { Count: 0 },
        };
        if (protocol is not { } known || !allowed || string.IsNullOrEmpty(wire.Ports) || !addressesOnly)
        {
            return null;
        }

        return new DigitalOceanFirewallRule(known, wire.Ports, other?.Addresses ?? []);
    }

    /// <summary>
    /// Builds the wire form of one rule.
    /// </summary>
    /// <param name="rule">The rule.</param>
    /// <param name="inbound">Whether the rule is inbound, which names its addresses as sources.</param>
    /// <returns>The rule as the platform takes it.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The protocol of the rule is not defined.</exception>
    private static DigitalOceanFirewallRuleWire ToWire(DigitalOceanFirewallRule rule, bool inbound)
    {
        var protocol = rule.Protocol switch
        {
            DigitalOceanFirewallProtocol.Tcp => DigitalOceanFirewallWords.Tcp,
            DigitalOceanFirewallProtocol.Udp => DigitalOceanFirewallWords.Udp,
            DigitalOceanFirewallProtocol.Icmp => DigitalOceanFirewallWords.Icmp,
            _ => throw new ArgumentOutOfRangeException(nameof(rule), rule.Protocol, "The protocol is not defined."),
        };
        var other = new DigitalOceanFirewallEndpointWire(rule.Addresses, null, null);
        return new DigitalOceanFirewallRuleWire(
            protocol,
            rule.Ports,
            null,
            inbound ? other : null,
            inbound ? null : other);
    }
}
