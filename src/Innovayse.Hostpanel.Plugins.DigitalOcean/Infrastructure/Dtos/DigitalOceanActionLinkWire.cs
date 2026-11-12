using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Dtos;

/// <summary>
/// A link to an action that a create started.
/// </summary>
/// <param name="Id">The numeric id of the action.</param>
/// <param name="Rel">The word that says what the action does, for example <c>create</c>.</param>
internal sealed record DigitalOceanActionLinkWire(
    [property: JsonPropertyName("id")] long Id,
    [property: JsonPropertyName("rel")] string? Rel);
