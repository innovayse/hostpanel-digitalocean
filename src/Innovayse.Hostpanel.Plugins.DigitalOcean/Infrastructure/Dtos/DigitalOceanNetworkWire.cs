using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Dtos;

/// <summary>
/// One network address of a droplet.
/// </summary>
/// <param name="IpAddress">The address as text.</param>
/// <param name="Type">The kind of network, <c>public</c> or <c>private</c>.</param>
internal sealed record DigitalOceanNetworkWire(
    [property: JsonPropertyName("ip_address")] string? IpAddress,
    [property: JsonPropertyName("type")] string? Type);
