using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Dtos;

/// <summary>
/// A droplet as DigitalOcean describes it; only the members the plugin reads.
/// </summary>
/// <param name="Id">The numeric id.</param>
/// <param name="Name">The droplet name.</param>
/// <param name="Status">The status word.</param>
/// <param name="SizeSlug">The slug of the size the droplet runs on.</param>
/// <param name="Tags">The tags, or <see langword="null"/> when the answer has none.</param>
/// <param name="Locked">Whether the platform holds the droplet for another change.</param>
/// <param name="Memory">The memory in megabytes.</param>
/// <param name="Disk">The size of the disk in gigabytes.</param>
/// <param name="Networks">The networks of the droplet.</param>
/// <param name="Size">The size of the droplet, or <see langword="null"/> when the answer has none.</param>
internal sealed record DigitalOceanDropletWire(
    [property: JsonPropertyName("id")] long Id,
    [property: JsonPropertyName("name")] string? Name,
    [property: JsonPropertyName("status")] string? Status,
    [property: JsonPropertyName("size_slug")] string? SizeSlug,
    [property: JsonPropertyName("tags")] IReadOnlyList<string>? Tags,
    [property: JsonPropertyName("locked")] bool? Locked,
    [property: JsonPropertyName("memory")] long? Memory,
    [property: JsonPropertyName("disk")] long? Disk,
    [property: JsonPropertyName("networks")] DigitalOceanNetworksWire? Networks,
    [property: JsonPropertyName("size")] DigitalOceanDropletSizeWire? Size);
