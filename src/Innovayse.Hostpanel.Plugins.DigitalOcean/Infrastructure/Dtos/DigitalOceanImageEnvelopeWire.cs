using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Dtos;

/// <summary>
/// The answer that holds one image.
/// </summary>
/// <param name="Image">The image, or <see langword="null"/>.</param>
internal sealed record DigitalOceanImageEnvelopeWire(
    [property: JsonPropertyName("image")] DigitalOceanImageWire? Image);
