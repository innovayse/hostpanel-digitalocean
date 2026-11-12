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
}
