namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Tests.Support;

/// <summary>
/// One image in the list of the snapshots of a droplet in the fake DigitalOcean: a snapshot, or an automatic backup.
/// </summary>
internal sealed class FakeSnapshot
{
    /// <summary>
    /// Gets or sets the numeric id.
    /// </summary>
    public long Id { get; set; }

    /// <summary>
    /// Gets or sets the name.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the kind of image, <c>snapshot</c> or <c>backup</c>.
    /// </summary>
    public string Type { get; set; } = "snapshot";

    /// <summary>
    /// Gets or sets the space the image takes, in gigabytes.
    /// </summary>
    public double SizeGigabytes { get; set; } = 2.5;
}
