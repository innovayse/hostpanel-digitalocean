namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;

/// <summary>
/// A cloud firewall of DigitalOcean as far as the plugin needs to know it.
/// </summary>
/// <param name="Id">The platform's id of the firewall, a UUID in its canonical lower case form.</param>
/// <param name="Name">The name of the firewall. DigitalOcean does not say it is unique.</param>
/// <param name="DropletIds">The ids of the droplets the firewall is applied to.</param>
/// <param name="Rules">
/// The rules of the firewall, or <see langword="null"/> when it holds a rule the plugin cannot describe.
/// </param>
internal sealed record DigitalOceanFirewall(
    string Id,
    string Name,
    IReadOnlyList<long> DropletIds,
    DigitalOceanFirewallRuleSet? Rules);
