namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;

/// <summary>
/// The names of the choices that can be made both as a plugin wide setting and per product. A setting is declared in
/// <c>plugin.json</c> under the same name, and the host sends a per product choice in
/// <c>ProductOptions</c> under it, so one word names the choice in both places.
/// </summary>
internal static class DigitalOceanOptionNames
{
    /// <summary>
    /// Whether a new droplet gets an IPv6 address.
    /// </summary>
    public const string Ipv6 = "ipv6";

    /// <summary>
    /// Whether a new droplet gets the monitoring agent.
    /// </summary>
    public const string Monitoring = "monitoring";

    /// <summary>
    /// Whether a new droplet gets automatic backups.
    /// </summary>
    public const string Backups = "backups";

    /// <summary>
    /// The id of the private network a new droplet joins.
    /// </summary>
    public const string VpcUuid = "vpcUuid";

    /// <summary>
    /// Whether a plan change grows the disk to the size of the new plan.
    /// </summary>
    public const string ResizeDisk = "resizeDisk";
}
