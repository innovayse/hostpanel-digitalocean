using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Dtos;

/// <summary>
/// The answer that holds a page of cloud firewalls.
/// </summary>
/// <param name="Firewalls">The firewalls on the page, or <see langword="null"/>.</param>
/// <param name="Links">The links, which say whether a next page exists, or <see langword="null"/>.</param>
/// <param name="Meta">The meta block, or <see langword="null"/>.</param>
internal sealed record DigitalOceanFirewallsWire(
    [property: JsonPropertyName("firewalls")] IReadOnlyList<DigitalOceanFirewallWire>? Firewalls,
    [property: JsonPropertyName("links")] DigitalOceanLinksWire? Links,
    [property: JsonPropertyName("meta")] DigitalOceanMetaWire? Meta);
