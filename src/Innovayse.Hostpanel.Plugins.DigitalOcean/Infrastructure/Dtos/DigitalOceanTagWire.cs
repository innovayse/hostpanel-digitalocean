using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Dtos;

/// <summary>
/// A tag: the body of the call that creates one, and the member of the answer that describes it.
/// </summary>
/// <param name="Name">The tag name.</param>
internal sealed record DigitalOceanTagWire([property: JsonPropertyName("name")] string? Name);
