using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Dtos;

/// <summary>
/// One resource a tag is put on or taken off.
/// </summary>
/// <param name="ResourceId">The id of the resource as text.</param>
/// <param name="ResourceType">The kind of resource, <c>droplet</c>.</param>
internal sealed record DigitalOceanTagResourceWire(
    [property: JsonPropertyName("resource_id")] string ResourceId,
    [property: JsonPropertyName("resource_type")] string ResourceType);
