using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Dtos;

/// <summary>
/// The body of the calls that put a tag on resources and take it off.
/// </summary>
/// <param name="Resources">The resources.</param>
internal sealed record DigitalOceanTagResourcesWire(
    [property: JsonPropertyName("resources")] IReadOnlyList<DigitalOceanTagResourceWire> Resources);
