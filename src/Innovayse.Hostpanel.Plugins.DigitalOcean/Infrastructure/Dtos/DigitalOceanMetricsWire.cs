using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Dtos;

/// <summary>
/// The answer of a metrics call.
/// </summary>
/// <param name="Data">The data block, or <see langword="null"/>.</param>
internal sealed record DigitalOceanMetricsWire([property: JsonPropertyName("data")] DigitalOceanMetricsDataWire? Data);
