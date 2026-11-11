using System.Net;
using System.Net.Sockets;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;

/// <summary>
/// Reads the addresses of a droplet. DigitalOcean lists them as text; the plugin hands one on only when it parses as an
/// address of the family it is meant for, so a malformed member never reaches the host as an address.
/// </summary>
public static class DigitalOceanAddresses
{
    /// <summary>
    /// The network type of an address that is reachable from the internet, as DigitalOcean words it.
    /// </summary>
    public const string PublicType = "public";

    /// <summary>
    /// The number of dots an IPv4 address written in dotted form has.
    /// </summary>
    private const int Ipv4DotCount = 3;

    /// <summary>
    /// Reads an IPv4 address.
    /// </summary>
    /// <param name="text">The <c>ip_address</c> member of an IPv4 network, or <see langword="null"/>.</param>
    /// <returns>
    /// The address in dotted form, or <see langword="null"/> when the text is not a dotted IPv4 address.
    /// </returns>
    public static string? Ipv4(string? text)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Count(character => character == '.') != Ipv4DotCount)
        {
            return null;
        }

        return IPAddress.TryParse(text, out var address) && address.AddressFamily == AddressFamily.InterNetwork
            ? address.ToString()
            : null;
    }

    /// <summary>
    /// Reads an IPv6 address.
    /// </summary>
    /// <param name="text">The <c>ip_address</c> member of an IPv6 network, or <see langword="null"/>.</param>
    /// <returns>
    /// The address in its shortest form, or <see langword="null"/> when the text is not an IPv6 address or carries
    /// a scope.
    /// </returns>
    public static string? Ipv6(string? text)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Contains('%'))
        {
            return null;
        }

        return IPAddress.TryParse(text, out var address) && address.AddressFamily == AddressFamily.InterNetworkV6
            ? address.ToString()
            : null;
    }
}
