using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Dtos;

/// <summary>
/// The paging links of a list answer. Only the presence of the next link is read; the plugin builds its own
/// page numbers.
/// </summary>
/// <param name="Next">The address of the next page, or <see langword="null"/> on the last page.</param>
internal sealed record DigitalOceanPagesWire([property: JsonPropertyName("next")] string? Next);
