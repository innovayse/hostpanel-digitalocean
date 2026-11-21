namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;

/// <summary>
/// A snapshot of a droplet, an image DigitalOcean keeps so the droplet can return to it.
/// </summary>
/// <param name="Id">The platform's numeric id of the snapshot; its decimal text is the id the host stores.</param>
/// <param name="Name">The name of the snapshot. DigitalOcean does not keep names unique.</param>
/// <param name="CreatedAt">When the platform made the snapshot, or <see langword="null"/> when it does not say.</param>
/// <param name="SizeBytes">The space the snapshot takes in bytes, or <see langword="null"/> if it does not say.</param>
internal sealed record DigitalOceanSnapshot(long Id, string Name, DateTimeOffset? CreatedAt, long? SizeBytes);
