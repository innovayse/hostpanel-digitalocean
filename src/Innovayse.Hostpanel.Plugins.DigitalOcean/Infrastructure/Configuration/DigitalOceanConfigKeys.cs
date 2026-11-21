using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Configuration;

/// <summary>
/// The keys of the plugin's settings, exactly as <c>plugin.json</c> declares them.
/// </summary>
internal static class DigitalOceanConfigKeys
{
    /// <summary>
    /// The slug of the region new droplets are created in, for example <c>fra1</c>.
    /// </summary>
    public const string Region = "region";

    /// <summary>
    /// Whether new droplets get an IPv6 address; on when not set.
    /// </summary>
    public const string Ipv6 = DigitalOceanOptionNames.Ipv6;

    /// <summary>
    /// Whether new droplets get the monitoring agent, which the usage figures need; on when not set.
    /// </summary>
    public const string Monitoring = DigitalOceanOptionNames.Monitoring;

    /// <summary>
    /// Whether new droplets get automatic backups, which DigitalOcean bills extra; off when not set.
    /// </summary>
    public const string Backups = DigitalOceanOptionNames.Backups;

    /// <summary>
    /// The id of the private network (VPC) new droplets join; the default network of the region when not set.
    /// </summary>
    public const string VpcUuid = DigitalOceanOptionNames.VpcUuid;

    /// <summary>
    /// Whether a plan change grows the disk to the size of the new plan, which cannot be undone; on when not set.
    /// </summary>
    public const string ResizeDisk = DigitalOceanOptionNames.ResizeDisk;
}
