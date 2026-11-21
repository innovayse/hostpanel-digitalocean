namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Configuration;

/// <summary>
/// The words of the rules of a cloud firewall, as the platform writes them.
/// </summary>
internal static class DigitalOceanFirewallWords
{
    /// <summary>
    /// The protocol word for TCP.
    /// </summary>
    public const string Tcp = "tcp";

    /// <summary>
    /// The protocol word for UDP.
    /// </summary>
    public const string Udp = "udp";

    /// <summary>
    /// The protocol word for ICMP.
    /// </summary>
    public const string Icmp = "icmp";

    /// <summary>
    /// The action word of a rule that allows traffic, which is the default of a rule that names none.
    /// </summary>
    public const string Allow = "allow";
}
