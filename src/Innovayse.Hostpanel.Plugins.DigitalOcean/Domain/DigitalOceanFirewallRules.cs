using System.Globalization;
using System.Net;
using System.Net.Sockets;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Enums;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;

/// <summary>
/// Translates the firewall rules of the host into the rules of a DigitalOcean cloud firewall and back. A cloud firewall
/// differs from the host's model in five ways, and each one is decided here once. It only allows, so a rule that denies
/// is refused; it has no rule for any protocol, so a rule for any protocol is refused too; it has no description of a
/// rule, so a rule that carries one is refused rather than stored without it; a direction with no rule drops all of
/// its traffic, so a set that names rules for one direction only gets explicit rules that allow all traffic of the
/// other direction, which are hidden again when the rules are read back, so the same set reads back as it was
/// written; and an empty set has no firewall at all, because a firewall with no rule would drop everything.
/// </summary>
internal static class DigitalOceanFirewallRules
{
    /// <summary>
    /// The port word for every port of a protocol, as the platform words it.
    /// </summary>
    public const string AllPorts = "0";

    /// <summary>
    /// The network that holds every IPv4 address.
    /// </summary>
    public const string AnyIpv4 = "0.0.0.0/0";

    /// <summary>
    /// The network that holds every IPv6 address.
    /// </summary>
    public const string AnyIpv6 = "::/0";

    /// <summary>
    /// The lowest port number.
    /// </summary>
    private const int MinPort = 1;

    /// <summary>
    /// The highest port number.
    /// </summary>
    private const int MaxPort = 65535;

    /// <summary>
    /// The longest network prefix of an IPv4 address.
    /// </summary>
    private const int MaxIpv4Prefix = 32;

    /// <summary>
    /// The longest network prefix of an IPv6 address.
    /// </summary>
    private const int MaxIpv6Prefix = 128;

    /// <summary>
    /// The number of dots an IPv4 address written in dotted form has.
    /// </summary>
    private const int Ipv4DotCount = 3;

    /// <summary>
    /// The character between the two ports of a range.
    /// </summary>
    private const char RangeSeparator = '-';

    /// <summary>
    /// The character between an address and the length of its network prefix.
    /// </summary>
    private const char PrefixSeparator = '/';

    /// <summary>
    /// The addresses that mean any address.
    /// </summary>
    private static readonly string[] AnyAddress = [AnyIpv4, AnyIpv6];

    /// <summary>
    /// The rules that allow all traffic of one direction: every port of TCP and UDP, and ICMP, to or from any address.
    /// </summary>
    private static readonly DigitalOceanFirewallRule[] AllowAll =
    [
        new(DigitalOceanFirewallProtocol.Tcp, AllPorts, AnyAddress),
        new(DigitalOceanFirewallProtocol.Udp, AllPorts, AnyAddress),
        new(DigitalOceanFirewallProtocol.Icmp, AllPorts, AnyAddress),
    ];

    /// <summary>
    /// Builds the rules of a cloud firewall from the rules of the host.
    /// </summary>
    /// <param name="rules">The whole set of rules the host wants; empty for none.</param>
    /// <param name="set">The rules of the firewall when the host's rules can be carried out.</param>
    /// <returns>
    /// <see langword="true"/> when every rule can be carried out. <see langword="false"/> when a rule denies, matches
    /// any protocol, carries a description, or has ports or an address that are not valid, in which case nothing may
    /// be sent.
    /// </returns>
    public static bool TryBuild(IReadOnlyList<VirtualServerFirewallRule> rules, out DigitalOceanFirewallRuleSet set)
    {
        set = new DigitalOceanFirewallRuleSet([], []);
        List<DigitalOceanFirewallRule> inbound = [];
        List<DigitalOceanFirewallRule> outbound = [];
        foreach (var rule in rules)
        {
            if (!TryBuildRule(rule, out var built))
            {
                return false;
            }

            var direction = rule.Direction == VirtualServerFirewallDirection.Inbound ? inbound : outbound;
            direction.Add(built);
        }

        // A direction with no rule drops all of its traffic, so the direction the host says nothing about is opened.
        if (outbound.Count == 0 && inbound.Count > 0)
        {
            outbound.AddRange(AllowAll);
        }
        else if (inbound.Count == 0 && outbound.Count > 0)
        {
            inbound.AddRange(AllowAll);
        }

        set = new DigitalOceanFirewallRuleSet(inbound, outbound);
        return true;
    }

    /// <summary>
    /// Describes the rules of a cloud firewall the way the host states them, the inbound rules first. The rules that
    /// allow all traffic of a direction, which <see cref="TryBuild"/> adds, are left out.
    /// </summary>
    /// <param name="set">The rules of the firewall.</param>
    /// <returns>The rules; one for each address of a rule, or one for any address.</returns>
    /// <exception cref="DigitalOceanApiException">
    /// A rule has ports the plugin cannot read, so the firewall cannot be told to the host without guessing.
    /// </exception>
    public static IReadOnlyList<VirtualServerFirewallRule> ToHost(DigitalOceanFirewallRuleSet set)
    {
        return
        [
            .. Stated(set.Inbound).SelectMany(rule => ToHost(VirtualServerFirewallDirection.Inbound, rule)),
            .. Stated(set.Outbound).SelectMany(rule => ToHost(VirtualServerFirewallDirection.Outbound, rule)),
        ];
    }

    /// <summary>
    /// Builds one cloud firewall rule from one rule of the host.
    /// </summary>
    /// <param name="rule">The rule of the host.</param>
    /// <param name="built">The rule of the firewall.</param>
    /// <returns><see langword="true"/> when the rule can be carried out.</returns>
    private static bool TryBuildRule(VirtualServerFirewallRule rule, out DigitalOceanFirewallRule built)
    {
        built = new DigitalOceanFirewallRule(DigitalOceanFirewallProtocol.Tcp, AllPorts, AnyAddress);
        var protocol = rule.Protocol switch
        {
            VirtualServerFirewallProtocol.Tcp => DigitalOceanFirewallProtocol.Tcp,
            VirtualServerFirewallProtocol.Udp => DigitalOceanFirewallProtocol.Udp,
            VirtualServerFirewallProtocol.Icmp => DigitalOceanFirewallProtocol.Icmp,
            _ => (DigitalOceanFirewallProtocol?)null,
        };
        if (protocol is not { } known
            || !string.IsNullOrEmpty(rule.Description)
            || rule.Action != VirtualServerFirewallAction.Allow
            || !Enum.IsDefined(rule.Direction))
        {
            return false;
        }

        if (!TryPorts(known, rule.PortFrom, rule.PortTo, out var ports)
            || !TryAddresses(rule.Address, out var addresses))
        {
            return false;
        }

        built = new DigitalOceanFirewallRule(known, ports, addresses);
        return true;
    }

    /// <summary>
    /// Words the ports of a rule the way the platform does.
    /// </summary>
    /// <param name="protocol">The protocol of the rule.</param>
    /// <param name="fromPort">The first port, or <see langword="null"/>.</param>
    /// <param name="toPort">The last port of a range, or <see langword="null"/>.</param>
    /// <param name="ports">The ports as the platform words them.</param>
    /// <returns><see langword="true"/> when the ports are valid for the protocol.</returns>
    private static bool TryPorts(DigitalOceanFirewallProtocol protocol, int? fromPort, int? toPort, out string ports)
    {
        ports = AllPorts;
        if (fromPort is null && toPort is null)
        {
            return true;
        }

        if (protocol == DigitalOceanFirewallProtocol.Icmp
            || fromPort is not { } first
            || first is < MinPort or > MaxPort
            || toPort is < MinPort or > MaxPort
            || toPort < first)
        {
            return false;
        }

        var start = first.ToString(CultureInfo.InvariantCulture);
        ports = toPort is { } last && last != first
            ? start + RangeSeparator + last.ToString(CultureInfo.InvariantCulture)
            : start;
        return true;
    }

    /// <summary>
    /// Reads the address of a rule.
    /// </summary>
    /// <param name="address">The address or network, or <see langword="null"/> for any address.</param>
    /// <param name="addresses">The addresses of the firewall rule, in their canonical form.</param>
    /// <returns><see langword="true"/> when the address is missing, or an IP address or a network of one.</returns>
    private static bool TryAddresses(string? address, out IReadOnlyList<string> addresses)
    {
        addresses = AnyAddress;
        if (address is null)
        {
            return true;
        }

        var parts = address.Trim().Split(PrefixSeparator);
        if (parts.Length > 2 || !TryIp(parts[0], out var ip))
        {
            return false;
        }

        if (parts.Length == 1)
        {
            addresses = [ip.ToString()];
            return true;
        }

        var longest = ip.AddressFamily == AddressFamily.InterNetwork ? MaxIpv4Prefix : MaxIpv6Prefix;
        if (!int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var prefix)
            || prefix > longest)
        {
            return false;
        }

        addresses = [ip.ToString() + PrefixSeparator + prefix.ToString(CultureInfo.InvariantCulture)];
        return true;
    }

    /// <summary>
    /// Reads an IP address written in full: four dotted numbers for IPv4, colons for IPv6, no scope.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="ip">The address.</param>
    /// <returns><see langword="true"/> when the text is an IP address in one of the two usual forms.</returns>
    private static bool TryIp(string text, out IPAddress ip)
    {
        ip = IPAddress.None;
        if (!IPAddress.TryParse(text, out var parsed) || text.Contains('%'))
        {
            return false;
        }

        var wellFormed = parsed.AddressFamily == AddressFamily.InterNetwork
            ? text.Count(character => character == '.') == Ipv4DotCount
            : text.Contains(':');
        ip = parsed;
        return wellFormed;
    }

    /// <summary>
    /// Takes the rules of one direction the way the host stated them, which leaves out the rules that
    /// <see cref="TryBuild"/> adds to keep the direction open.
    /// </summary>
    /// <param name="rules">The rules of one direction of a firewall.</param>
    /// <returns>No rule when they are exactly the ones that allow all traffic, otherwise the rules.</returns>
    private static IReadOnlyList<DigitalOceanFirewallRule> Stated(IReadOnlyList<DigitalOceanFirewallRule> rules)
    {
        var allowAll = rules.Count == AllowAll.Length
            && rules.Zip(AllowAll).All(pair => pair.First.IsSameAs(pair.Second));
        return allowAll ? [] : rules;
    }

    /// <summary>
    /// Describes one cloud firewall rule as rules of the host.
    /// </summary>
    /// <param name="direction">The direction of the rule.</param>
    /// <param name="rule">The rule.</param>
    /// <returns>
    /// One rule for each address, or one rule for any address when the rule holds exactly the two networks for it.
    /// </returns>
    /// <exception cref="DigitalOceanApiException">The ports cannot be read.</exception>
    private static List<VirtualServerFirewallRule> ToHost(
        VirtualServerFirewallDirection direction,
        DigitalOceanFirewallRule rule)
    {
        var (firstPort, lastPort) = ReadPorts(rule);
        var protocol = rule.Protocol switch
        {
            DigitalOceanFirewallProtocol.Tcp => VirtualServerFirewallProtocol.Tcp,
            DigitalOceanFirewallProtocol.Udp => VirtualServerFirewallProtocol.Udp,
            DigitalOceanFirewallProtocol.Icmp => VirtualServerFirewallProtocol.Icmp,
            _ => throw new ArgumentOutOfRangeException(nameof(rule), rule.Protocol, "The protocol is not defined."),
        };
        var any = rule.Addresses.Count == AnyAddress.Length
            && AnyAddress.All(network => rule.Addresses.Contains(network, StringComparer.OrdinalIgnoreCase));
        List<string?> addresses = any ? [null] : [.. rule.Addresses];
        return addresses
            .Select(address => new VirtualServerFirewallRule(
                direction,
                VirtualServerFirewallAction.Allow,
                protocol,
                firstPort,
                lastPort,
                address,
                null))
            .ToList();
    }

    /// <summary>
    /// Reads the ports of a firewall rule.
    /// </summary>
    /// <param name="rule">The rule.</param>
    /// <returns>The first and the last port; both <see langword="null"/> for every port or for ICMP.</returns>
    /// <exception cref="DigitalOceanApiException">The ports are not a port, a range or every port.</exception>
    private static (int? From, int? To) ReadPorts(DigitalOceanFirewallRule rule)
    {
        if (rule.Ports == AllPorts)
        {
            return (null, null);
        }

        var parts = rule.Ports.Split(RangeSeparator);
        var numbers = parts
            .Select(part => int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : 0)
            .ToList();
        var valid = rule.Protocol != DigitalOceanFirewallProtocol.Icmp
            && numbers.Count is 1 or 2
            && numbers.All(port => port is >= MinPort and <= MaxPort);
        if (!valid)
        {
            throw new DigitalOceanApiException(
                DigitalOceanApiFailureKind.InvalidAnswer,
                "the firewall holds ports the plugin cannot read");
        }

        return (numbers[0], numbers.Count == 2 ? numbers[1] : null);
    }
}
