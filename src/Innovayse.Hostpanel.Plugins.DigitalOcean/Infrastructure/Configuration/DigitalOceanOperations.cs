namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Configuration;

/// <summary>
/// The labels of the calls the plugin makes, used in log lines and exception messages instead of an address, so no
/// droplet id or name appears in either.
/// </summary>
internal static class DigitalOceanOperations
{
    /// <summary>
    /// Reads one droplet.
    /// </summary>
    public const string GetDroplet = "get droplet";

    /// <summary>
    /// Looks the droplets up by the tag of their service.
    /// </summary>
    public const string FindDroplets = "find droplets";

    /// <summary>
    /// Reads a page of droplets.
    /// </summary>
    public const string ListDroplets = "list droplets";

    /// <summary>
    /// Reads the sizes.
    /// </summary>
    public const string ListPlans = "list sizes";

    /// <summary>
    /// Reads the regions.
    /// </summary>
    public const string ListRegions = "list regions";

    /// <summary>
    /// Reads the distribution images.
    /// </summary>
    public const string ListImages = "list images";

    /// <summary>
    /// Reads one image.
    /// </summary>
    public const string GetImage = "get image";

    /// <summary>
    /// Creates a droplet.
    /// </summary>
    public const string CreateDroplet = "create droplet";

    /// <summary>
    /// Deletes a droplet.
    /// </summary>
    public const string DeleteDroplet = "delete droplet";

    /// <summary>
    /// Reads the processor time counters of a droplet.
    /// </summary>
    public const string ReadCpu = "read processor time";

    /// <summary>
    /// Reads the total memory of a droplet.
    /// </summary>
    public const string ReadMemoryTotal = "read total memory";

    /// <summary>
    /// Reads the available memory of a droplet.
    /// </summary>
    public const string ReadMemoryAvailable = "read available memory";

    /// <summary>
    /// Powers a droplet on.
    /// </summary>
    public const string PowerOn = "power on";

    /// <summary>
    /// Asks a droplet to shut down.
    /// </summary>
    public const string Shutdown = "shut down";

    /// <summary>
    /// Cuts the power of a droplet.
    /// </summary>
    public const string PowerOff = "power off";

    /// <summary>
    /// Restarts a droplet.
    /// </summary>
    public const string Reboot = "reboot";

    /// <summary>
    /// Moves a droplet to another size.
    /// </summary>
    public const string Resize = "resize";

    /// <summary>
    /// Reads an action while waiting for it.
    /// </summary>
    public const string GetAction = "get action";

    /// <summary>
    /// Reads the recent actions of a droplet.
    /// </summary>
    public const string ListActions = "list actions";

    /// <summary>
    /// Reads the snapshots of a droplet.
    /// </summary>
    public const string ListSnapshots = "list snapshots";

    /// <summary>
    /// Takes a snapshot of a droplet.
    /// </summary>
    public const string CreateSnapshot = "create snapshot";

    /// <summary>
    /// Deletes a snapshot.
    /// </summary>
    public const string DeleteSnapshot = "delete snapshot";

    /// <summary>
    /// Rebuilds a droplet from an image, which is how it returns to a snapshot.
    /// </summary>
    public const string Rebuild = "rebuild";

    /// <summary>
    /// Reads the cloud firewalls.
    /// </summary>
    public const string ListFirewalls = "list firewalls";

    /// <summary>
    /// Creates a cloud firewall.
    /// </summary>
    public const string CreateFirewall = "create firewall";

    /// <summary>
    /// Replaces the rules of a cloud firewall.
    /// </summary>
    public const string ReplaceFirewall = "replace firewall";

    /// <summary>
    /// Deletes a cloud firewall.
    /// </summary>
    public const string DeleteFirewall = "delete firewall";
}
