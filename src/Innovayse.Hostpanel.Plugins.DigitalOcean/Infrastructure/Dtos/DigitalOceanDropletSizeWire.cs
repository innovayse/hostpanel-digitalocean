using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Dtos;

/// <summary>
/// The size a droplet runs on, as the droplet describes it; only the member the plugin reads.
/// </summary>
/// <param name="Transfer">The public traffic the size includes, in terabytes, or <see langword="null"/>.</param>
internal sealed record DigitalOceanDropletSizeWire([property: JsonPropertyName("transfer")] double? Transfer);
