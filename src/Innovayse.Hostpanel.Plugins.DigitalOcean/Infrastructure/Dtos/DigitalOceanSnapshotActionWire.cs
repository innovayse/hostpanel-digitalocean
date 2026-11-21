using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Dtos;

/// <summary>
/// The body of the action that takes a snapshot.
/// </summary>
/// <param name="Type">The action type, <c>snapshot</c>.</param>
/// <param name="Name">The name of the snapshot.</param>
internal sealed record DigitalOceanSnapshotActionWire(
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("name")] string Name);
