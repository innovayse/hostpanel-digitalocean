using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Dtos;

/// <summary>
/// The answer to a create call: the droplet as far as it exists yet, and the links to the actions the create started.
/// </summary>
/// <param name="Droplet">The droplet, or <see langword="null"/>.</param>
/// <param name="Links">The links, or <see langword="null"/>.</param>
internal sealed record DigitalOceanCreateReplyWire(
    [property: JsonPropertyName("droplet")] DigitalOceanDropletWire? Droplet,
    [property: JsonPropertyName("links")] DigitalOceanLinksWire? Links);
