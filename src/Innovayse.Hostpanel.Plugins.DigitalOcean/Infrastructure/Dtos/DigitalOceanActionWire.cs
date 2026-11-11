using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Dtos;

/// <summary>
/// An action, the unit of work behind a change of a droplet.
/// </summary>
/// <param name="Id">The numeric id of the action.</param>
/// <param name="Status">The status word.</param>
internal sealed record DigitalOceanActionWire(
    [property: JsonPropertyName("id")] long Id,
    [property: JsonPropertyName("status")] string? Status);
