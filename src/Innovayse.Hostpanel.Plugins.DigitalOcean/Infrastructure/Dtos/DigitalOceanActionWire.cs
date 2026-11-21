using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Dtos;

/// <summary>
/// An action, the unit of work behind a change of a droplet.
/// </summary>
/// <param name="Id">The numeric id of the action.</param>
/// <param name="Status">The status word.</param>
/// <param name="Type">The type word, or <see langword="null"/> when the answer has none.</param>
/// <param name="StartedAt">When the action started, as an ISO 8601 time, or <see langword="null"/>.</param>
internal sealed record DigitalOceanActionWire(
    [property: JsonPropertyName("id")] long Id,
    [property: JsonPropertyName("status")] string? Status,
    [property: JsonPropertyName("type")] string? Type,
    [property: JsonPropertyName("started_at")] string? StartedAt);
