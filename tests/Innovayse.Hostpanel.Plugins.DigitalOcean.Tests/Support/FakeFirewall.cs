using System.Text.Json;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Tests.Support;

/// <summary>
/// One cloud firewall the fake DigitalOcean holds. Its rules are kept as the JSON the platform was given, so what the
/// fake answers is what the plugin wrote.
/// </summary>
internal sealed class FakeFirewall
{
    /// <summary>
    /// Gets or sets the id, a UUID.
    /// </summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the name.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the ids of the droplets the firewall is applied to.
    /// </summary>
    public List<long> DropletIds { get; set; } = [];

    /// <summary>
    /// Gets or sets the inbound rules as JSON.
    /// </summary>
    public List<JsonElement> InboundRules { get; set; } = [];

    /// <summary>
    /// Gets or sets the outbound rules as JSON.
    /// </summary>
    public List<JsonElement> OutboundRules { get; set; } = [];
}
