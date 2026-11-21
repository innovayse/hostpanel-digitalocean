namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Enums;

/// <summary>
/// The protocols a rule of a DigitalOcean cloud firewall can match. The values start at 1.
/// </summary>
internal enum DigitalOceanFirewallProtocol
{
    /// <summary>
    /// TCP, with a port, a range of ports or all ports.
    /// </summary>
    Tcp = 1,

    /// <summary>
    /// UDP, with a port, a range of ports or all ports.
    /// </summary>
    Udp = 2,

    /// <summary>
    /// ICMP, which has no ports.
    /// </summary>
    Icmp = 3,
}
