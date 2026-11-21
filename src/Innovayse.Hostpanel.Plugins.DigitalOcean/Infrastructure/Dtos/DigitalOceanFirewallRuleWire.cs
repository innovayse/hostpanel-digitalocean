using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Dtos;

/// <summary>
/// One rule of a cloud firewall. An inbound rule names its sources and an outbound rule its destinations; the plugin
/// writes no action, so the platform's default, allow, applies.
/// </summary>
/// <param name="Protocol">The protocol word: <c>tcp</c>, <c>udp</c> or <c>icmp</c>.</param>
/// <param name="Ports">A port, a range, or <c>0</c> for every port.</param>
/// <param name="Action">The action word the platform reports, or <see langword="null"/>.</param>
/// <param name="Sources">Where the traffic comes from, for an inbound rule.</param>
/// <param name="Destinations">Where the traffic goes to, for an outbound rule.</param>
internal sealed record DigitalOceanFirewallRuleWire(
    [property: JsonPropertyName("protocol")] string? Protocol,
    [property: JsonPropertyName("ports")] string? Ports,
    [property: JsonPropertyName("action")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? Action,
    [property: JsonPropertyName("sources")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    DigitalOceanFirewallEndpointWire? Sources,
    [property: JsonPropertyName("destinations")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    DigitalOceanFirewallEndpointWire? Destinations);
