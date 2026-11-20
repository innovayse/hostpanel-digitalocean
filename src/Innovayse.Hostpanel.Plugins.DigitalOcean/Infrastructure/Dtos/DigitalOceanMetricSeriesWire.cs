using System.Text.Json;
using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Dtos;

/// <summary>
/// One series of a metrics answer.
/// </summary>
/// <param name="Metric">The labels of the series, such as the processor mode, or <see langword="null"/>.</param>
/// <param name="Values">
/// The samples, each a pair of a time in seconds since the epoch and the value as text, or <see langword="null"/>.
/// </param>
internal sealed record DigitalOceanMetricSeriesWire(
    [property: JsonPropertyName("metric")] IReadOnlyDictionary<string, string>? Metric,
    [property: JsonPropertyName("values")] IReadOnlyList<IReadOnlyList<JsonElement>>? Values);
