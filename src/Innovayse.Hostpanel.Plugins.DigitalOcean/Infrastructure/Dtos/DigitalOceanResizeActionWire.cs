using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Dtos;

/// <summary>
/// The body of a resize action.
/// </summary>
/// <param name="Type">The action type, <c>resize</c>.</param>
/// <param name="Size">The slug of the size to move to.</param>
/// <param name="Disk">Whether the disk grows to the size of the new plan; that cannot be undone.</param>
internal sealed record DigitalOceanResizeActionWire(
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("size")] string Size,
    [property: JsonPropertyName("disk")] bool Disk);
