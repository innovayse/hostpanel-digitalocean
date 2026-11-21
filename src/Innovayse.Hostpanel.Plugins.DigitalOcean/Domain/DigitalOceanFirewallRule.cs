using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;

/// <summary>
/// One rule of a DigitalOcean cloud firewall: traffic of a protocol and ports that is allowed to or from a list of
/// addresses. A cloud firewall only allows, so the rule has no action: traffic that no rule allows is dropped.
/// </summary>
/// <param name="Protocol">The protocol the rule matches.</param>
/// <param name="Ports">
/// The ports as the platform words them: a single port, a range such as <c>8000-9000</c>, or <c>0</c> for every port
/// (also the only value for ICMP).
/// </param>
/// <param name="Addresses">
/// The addresses or networks (CIDR) of the other side the rule allows: its sources for traffic that arrives, its
/// destinations for traffic that leaves.
/// </param>
internal sealed record DigitalOceanFirewallRule(
    DigitalOceanFirewallProtocol Protocol,
    string Ports,
    IReadOnlyList<string> Addresses)
{
    /// <summary>
    /// Tells whether another rule is the same rule: the same protocol, ports and addresses in the same order, the
    /// addresses compared without regard to case.
    /// </summary>
    /// <param name="other">The other rule.</param>
    /// <returns><see langword="true"/> when the two rules allow the same traffic in the same words.</returns>
    public bool IsSameAs(DigitalOceanFirewallRule other)
    {
        return Protocol == other.Protocol
            && string.Equals(Ports, other.Ports, StringComparison.Ordinal)
            && Addresses.SequenceEqual(other.Addresses, StringComparer.OrdinalIgnoreCase);
    }
}
