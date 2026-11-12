namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Enums;

/// <summary>
/// The status DigitalOcean reports for a droplet. The values start at 1; a status the plugin does not know is
/// <see cref="Unknown"/>.
/// </summary>
internal enum DigitalOceanDropletStatus
{
    /// <summary>
    /// The droplet is being created.
    /// </summary>
    New = 1,

    /// <summary>
    /// The droplet is running.
    /// </summary>
    Active = 2,

    /// <summary>
    /// The droplet is powered off.
    /// </summary>
    Off = 3,

    /// <summary>
    /// The droplet is archived and cannot be changed.
    /// </summary>
    Archive = 4,

    /// <summary>
    /// The platform reported a status the plugin does not know, or none.
    /// </summary>
    Unknown = 5,
}
