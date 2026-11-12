using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Dtos;

/// <summary>
/// The meta block of a list answer.
/// </summary>
/// <param name="Total">How many items the whole list holds, or <see langword="null"/>.</param>
internal sealed record DigitalOceanMetaWire([property: JsonPropertyName("total")] int? Total);
