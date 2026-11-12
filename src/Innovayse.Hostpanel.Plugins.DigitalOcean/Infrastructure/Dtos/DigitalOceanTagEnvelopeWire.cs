using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Dtos;

/// <summary>
/// The answer that holds one tag.
/// </summary>
/// <param name="Tag">The tag, or <see langword="null"/>.</param>
internal sealed record DigitalOceanTagEnvelopeWire([property: JsonPropertyName("tag")] DigitalOceanTagWire? Tag);
