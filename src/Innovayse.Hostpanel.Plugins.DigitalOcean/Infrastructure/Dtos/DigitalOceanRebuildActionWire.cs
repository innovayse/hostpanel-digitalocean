using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Dtos;

/// <summary>
/// The body of the action that replaces the disk of a droplet by an image.
/// </summary>
/// <param name="Type">The action type, <c>rebuild</c>.</param>
/// <param name="Image">The numeric id of the image, here a snapshot.</param>
internal sealed record DigitalOceanRebuildActionWire(
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("image")] long Image);
