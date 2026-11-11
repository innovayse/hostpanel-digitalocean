using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Dtos;

/// <summary>
/// The answer that holds one action: the answer to a change, and to the read of an action.
/// </summary>
/// <param name="Action">The action, or <see langword="null"/>.</param>
internal sealed record DigitalOceanActionEnvelopeWire(
    [property: JsonPropertyName("action")] DigitalOceanActionWire? Action);
