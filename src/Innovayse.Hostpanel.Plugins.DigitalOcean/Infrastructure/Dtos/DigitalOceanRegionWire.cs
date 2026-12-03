using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Dtos;

/// <summary>
/// A region as DigitalOcean describes it in <c>GET /v2/regions</c>; only the members the plugin reads.
/// </summary>
/// <param name="Slug">The id of the region, for example <c>nyc3</c>.</param>
/// <param name="Name">The display name, for example <c>New York 3</c>.</param>
/// <param name="Available">Whether new droplets can be created in the region.</param>
internal sealed record DigitalOceanRegionWire(
    [property: JsonPropertyName("slug")] string? Slug,
    [property: JsonPropertyName("name")] string? Name,
    [property: JsonPropertyName("available")] bool? Available);
