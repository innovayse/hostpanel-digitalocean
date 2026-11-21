using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Dtos;

/// <summary>
/// The body of the call that creates a cloud firewall, and of the call that replaces one, which takes the whole
/// description: whatever it leaves out goes back to its default.
/// </summary>
/// <param name="Name">The name of the firewall.</param>
/// <param name="InboundRules">The inbound rules.</param>
/// <param name="OutboundRules">The outbound rules.</param>
/// <param name="DropletIds">The ids of the droplets the firewall is applied to.</param>
/// <param name="Tags">The tags the firewall is applied to; none.</param>
internal sealed record DigitalOceanFirewallBodyWire(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("inbound_rules")] IReadOnlyList<DigitalOceanFirewallRuleWire> InboundRules,
    [property: JsonPropertyName("outbound_rules")] IReadOnlyList<DigitalOceanFirewallRuleWire> OutboundRules,
    [property: JsonPropertyName("droplet_ids")] IReadOnlyList<long> DropletIds,
    [property: JsonPropertyName("tags")] IReadOnlyList<string> Tags);
