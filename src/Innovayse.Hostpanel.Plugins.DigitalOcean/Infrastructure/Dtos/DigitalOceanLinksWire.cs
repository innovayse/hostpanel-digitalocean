using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Dtos;

/// <summary>
/// The links block of an answer: the pages of a list, and the actions a create started.
/// </summary>
/// <param name="Pages">The paging links, or <see langword="null"/>.</param>
/// <param name="Actions">The links to the actions a create started, or <see langword="null"/>.</param>
internal sealed record DigitalOceanLinksWire(
    [property: JsonPropertyName("pages")] DigitalOceanPagesWire? Pages,
    [property: JsonPropertyName("actions")] IReadOnlyList<DigitalOceanActionLinkWire>? Actions);
