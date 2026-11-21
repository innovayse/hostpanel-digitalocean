using System.Globalization;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;

/// <summary>
/// The name of the one firewall the plugin keeps for a service. The name tells the firewall of the plugin from any
/// firewall of the customer, which the plugin never reads, changes or deletes. DigitalOcean allows letters, digits,
/// dots and hyphens in a name, and the name starts with a letter or a digit.
/// </summary>
internal static class DigitalOceanFirewallNames
{
    /// <summary>
    /// The start of the name of the firewall of a service.
    /// </summary>
    public const string ServicePrefix = "hostpanel-";

    /// <summary>
    /// Builds the name of the firewall of a service.
    /// </summary>
    /// <param name="serviceId">The host's id of the service.</param>
    /// <returns>The name.</returns>
    public static string ForService(int serviceId)
    {
        return ServicePrefix + serviceId.ToString(CultureInfo.InvariantCulture);
    }
}
