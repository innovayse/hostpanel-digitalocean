using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Dtos;

/// <summary>
/// One page of the list of regions.
/// </summary>
/// <param name="Regions">The regions on the page, or <see langword="null"/> when the answer has none.</param>
/// <param name="Links">The links, which say whether a next page exists, or <see langword="null"/>.</param>
/// <param name="Meta">The meta block, or <see langword="null"/>.</param>
internal sealed record DigitalOceanRegionsWire(
    [property: JsonPropertyName("regions")] IReadOnlyList<DigitalOceanRegionWire>? Regions,
    [property: JsonPropertyName("links")] DigitalOceanLinksWire? Links,
    [property: JsonPropertyName("meta")] DigitalOceanMetaWire? Meta);
