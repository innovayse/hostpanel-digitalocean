using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Dtos;

/// <summary>
/// The answer that holds one cloud firewall: the answer to a create and to a replace.
/// </summary>
/// <param name="Firewall">The firewall, or <see langword="null"/>.</param>
internal sealed record DigitalOceanFirewallEnvelopeWire(
    [property: JsonPropertyName("firewall")] DigitalOceanFirewallWire? Firewall);
