namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Enums;

/// <summary>
/// The state of a DigitalOcean action, the unit of work behind every change of a droplet. The values start at 1.
/// </summary>
internal enum DigitalOceanActionState
{
    /// <summary>
    /// The action is still running; the plugin polls it.
    /// </summary>
    InProgress = 1,

    /// <summary>
    /// The action finished and the change is in place.
    /// </summary>
    Completed = 2,

    /// <summary>
    /// The action ended with an error; what state the droplet is left in is not known.
    /// </summary>
    Errored = 3,

    /// <summary>
    /// The platform reported a state the plugin does not know, or none.
    /// </summary>
    Unknown = 4,
}
