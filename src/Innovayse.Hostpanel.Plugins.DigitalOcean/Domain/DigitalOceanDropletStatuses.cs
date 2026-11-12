using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;

/// <summary>
/// Reads the droplet status words of DigitalOcean.
/// </summary>
internal static class DigitalOceanDropletStatuses
{
    /// <summary>
    /// The word for a droplet being created.
    /// </summary>
    public const string New = "new";

    /// <summary>
    /// The word for a running droplet.
    /// </summary>
    public const string Active = "active";

    /// <summary>
    /// The word for a powered off droplet.
    /// </summary>
    public const string Off = "off";

    /// <summary>
    /// The word for an archived droplet.
    /// </summary>
    public const string Archive = "archive";

    /// <summary>
    /// Reads a status word by its exact name.
    /// </summary>
    /// <param name="status">
    /// The <c>status</c> member of a droplet, or <see langword="null"/> when the answer had none.
    /// </param>
    /// <returns>
    /// The status; <see cref="DigitalOceanDropletStatus.Unknown"/> for a word the plugin does not know.
    /// </returns>
    public static DigitalOceanDropletStatus Parse(string? status)
    {
        return status switch
        {
            New => DigitalOceanDropletStatus.New,
            Active => DigitalOceanDropletStatus.Active,
            Off => DigitalOceanDropletStatus.Off,
            Archive => DigitalOceanDropletStatus.Archive,
            _ => DigitalOceanDropletStatus.Unknown,
        };
    }
}
