using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Dtos;

/// <summary>
/// The answer that holds a page of the actions of a droplet, the newest first.
/// </summary>
/// <param name="Actions">The actions on the page, or <see langword="null"/>.</param>
internal sealed record DigitalOceanActionsWire(
    [property: JsonPropertyName("actions")] IReadOnlyList<DigitalOceanActionWire>? Actions);
