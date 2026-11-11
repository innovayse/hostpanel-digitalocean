using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Dtos;

/// <summary>
/// The body of a rebuild action.
/// </summary>
/// <param name="Type">The action type, <c>rebuild</c>.</param>
/// <param name="Image">The slug of the image to install.</param>
internal sealed record DigitalOceanRebuildActionWire(
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("image")] string Image);
