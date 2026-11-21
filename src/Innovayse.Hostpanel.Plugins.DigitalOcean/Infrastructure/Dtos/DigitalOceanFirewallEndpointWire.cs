using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Dtos;

/// <summary>
/// The other side of a firewall rule: its sources for traffic that arrives, its destinations for traffic that leaves.
/// The plugin writes addresses only. The other selectors are read so that a rule written by hand, which the plugin
/// cannot describe, is recognised instead of being taken for a rule on every address.
/// </summary>
/// <param name="Addresses">The addresses or networks (CIDR), or <see langword="null"/>.</param>
/// <param name="Tags">The tags of the droplets the rule names, or <see langword="null"/>.</param>
/// <param name="LoadBalancerUids">The ids of the load balancers the rule names, or <see langword="null"/>.</param>
internal sealed record DigitalOceanFirewallEndpointWire(
    [property: JsonPropertyName("addresses")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<string>? Addresses,
    [property: JsonPropertyName("tags")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<string>? Tags,
    [property: JsonPropertyName("load_balancer_uids")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<string>? LoadBalancerUids);
