namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;

/// <summary>
/// The options a new droplet is created with, beyond its name, size and image.
/// </summary>
/// <param name="Ipv6">Whether the droplet gets an IPv6 address.</param>
/// <param name="Monitoring">Whether the monitoring agent is installed, which the usage figures need.</param>
/// <param name="Backups">Whether DigitalOcean takes automatic backups, which the platform bills extra.</param>
/// <param name="VpcUuid">The id of the private network the droplet joins, or <see langword="null"/> for none.</param>
internal sealed record DigitalOceanDropletOptions(bool Ipv6, bool Monitoring, bool Backups, string? VpcUuid);
