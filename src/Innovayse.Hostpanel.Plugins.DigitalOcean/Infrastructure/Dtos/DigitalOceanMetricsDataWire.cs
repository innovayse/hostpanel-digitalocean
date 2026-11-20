using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Dtos;

/// <summary>
/// The data block of a metrics answer.
/// </summary>
/// <param name="Result">One series per unique set of labels, or <see langword="null"/>.</param>
internal sealed record DigitalOceanMetricsDataWire(
    [property: JsonPropertyName("result")] IReadOnlyList<DigitalOceanMetricSeriesWire>? Result);
