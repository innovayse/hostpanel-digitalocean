using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Dtos;

/// <summary>
/// A cloud firewall as the platform describes it.
/// </summary>
/// <param name="Id">The id, a UUID.</param>
/// <param name="Name">The name.</param>
/// <param name="DropletIds">The ids of the droplets the firewall is applied to, or <see langword="null"/>.</param>
/// <param name="InboundRules">The inbound rules, or <see langword="null"/>.</param>
/// <param name="OutboundRules">The outbound rules, or <see langword="null"/>.</param>
internal sealed record DigitalOceanFirewallWire(
    [property: JsonPropertyName("id")] string? Id,
    [property: JsonPropertyName("name")] string? Name,
    [property: JsonPropertyName("droplet_ids")] IReadOnlyList<long>? DropletIds,
    [property: JsonPropertyName("inbound_rules")] IReadOnlyList<DigitalOceanFirewallRuleWire>? InboundRules,
    [property: JsonPropertyName("outbound_rules")] IReadOnlyList<DigitalOceanFirewallRuleWire>? OutboundRules);
