using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Dtos;

/// <summary>
/// The answer that holds one droplet.
/// </summary>
/// <param name="Droplet">The droplet, or <see langword="null"/>.</param>
internal sealed record DigitalOceanDropletEnvelopeWire(
    [property: JsonPropertyName("droplet")] DigitalOceanDropletWire? Droplet);
