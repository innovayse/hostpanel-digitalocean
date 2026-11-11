using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Dtos;

/// <summary>
/// The networks of a droplet.
/// </summary>
/// <param name="V4">The IPv4 addresses, or <see langword="null"/>.</param>
/// <param name="V6">The IPv6 addresses, or <see langword="null"/>.</param>
internal sealed record DigitalOceanNetworksWire(
    [property: JsonPropertyName("v4")] List<DigitalOceanNetworkWire>? V4,
    [property: JsonPropertyName("v6")] List<DigitalOceanNetworkWire>? V6);
