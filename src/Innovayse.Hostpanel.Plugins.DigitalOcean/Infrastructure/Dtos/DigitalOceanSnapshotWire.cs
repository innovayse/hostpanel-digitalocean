using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Dtos;

/// <summary>
/// An image in the list of the snapshots of a droplet. The list holds the snapshots and the backups of the droplet,
/// told apart by the type.
/// </summary>
/// <param name="Id">The numeric id of the image.</param>
/// <param name="Name">The name of the image.</param>
/// <param name="CreatedAt">When the image was made, as an ISO 8601 time, or <see langword="null"/>.</param>
/// <param name="SizeGigabytes">The space the image takes in gigabytes, or <see langword="null"/>.</param>
/// <param name="Type">The kind of image, <c>snapshot</c> or <c>backup</c>.</param>
internal sealed record DigitalOceanSnapshotWire(
    [property: JsonPropertyName("id")] long Id,
    [property: JsonPropertyName("name")] string? Name,
    [property: JsonPropertyName("created_at")] string? CreatedAt,
    [property: JsonPropertyName("size_gigabytes")] double? SizeGigabytes,
    [property: JsonPropertyName("type")] string? Type);
