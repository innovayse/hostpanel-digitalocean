namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Configuration;

/// <summary>
/// The names of the labels the series of a metrics answer carry.
/// </summary>
internal static class DigitalOceanMetricLabels
{
    /// <summary>
    /// The processor mode of a processor time series, such as <c>idle</c> or <c>user</c>.
    /// </summary>
    public const string Mode = "mode";

    /// <summary>
    /// The id of the droplet a series belongs to.
    /// </summary>
    public const string HostId = "host_id";
}
