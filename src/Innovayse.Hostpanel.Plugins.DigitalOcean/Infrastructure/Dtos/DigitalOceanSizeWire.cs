using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Dtos;

/// <summary>
/// A size, which the host calls a plan.
/// </summary>
/// <param name="Slug">The slug, which identifies the size.</param>
/// <param name="Vcpus">The number of virtual processors, or <see langword="null"/>.</param>
/// <param name="Memory">The memory in megabytes, or <see langword="null"/>.</param>
/// <param name="Disk">The disk size in gigabytes, or <see langword="null"/>.</param>
/// <param name="Available">Whether new droplets can be created with this size.</param>
/// <param name="Regions">The slugs of the regions the size is offered in, or <see langword="null"/>.</param>
internal sealed record DigitalOceanSizeWire(
    [property: JsonPropertyName("slug")] string? Slug,
    [property: JsonPropertyName("vcpus")] int? Vcpus,
    [property: JsonPropertyName("memory")] long? Memory,
    [property: JsonPropertyName("disk")] long? Disk,
    [property: JsonPropertyName("available")] bool? Available,
    [property: JsonPropertyName("regions")] IReadOnlyList<string>? Regions);
