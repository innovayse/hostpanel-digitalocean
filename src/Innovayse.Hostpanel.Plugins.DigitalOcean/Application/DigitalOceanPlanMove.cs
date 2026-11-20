using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Application;

/// <summary>
/// One plan change in progress: the droplet as it was read, the plan it moves to and what is known about it.
/// </summary>
/// <param name="Droplet">The droplet, as it was read before the change.</param>
/// <param name="ServiceId">The host's id of the service the droplet belongs to.</param>
/// <param name="Plan">The slug of the plan the droplet moves to.</param>
/// <param name="GrowDisk">Whether the disk grows to the size of the new plan, which the platform cannot undo.</param>
/// <param name="WasRunning">Whether the droplet is to be powered on again afterwards.</param>
/// <param name="Marked">Whether the plugin's store already holds the mark that says so.</param>
internal sealed record DigitalOceanPlanMove(
    DigitalOceanDroplet Droplet,
    int ServiceId,
    string Plan,
    bool GrowDisk,
    bool WasRunning,
    bool Marked);
