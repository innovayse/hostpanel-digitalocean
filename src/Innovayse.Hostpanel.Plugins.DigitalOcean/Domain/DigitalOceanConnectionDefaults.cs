namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;

/// <summary>
/// The one address the plugin sends a token to. A server record that names any other host or port gets no request, so
/// an account token can never be sent to a place other than DigitalOcean itself.
/// </summary>
internal static class DigitalOceanConnectionDefaults
{
    /// <summary>
    /// The host name of the API, the only host the plugin talks to.
    /// </summary>
    public const string Host = "api.digitalocean.com";

    /// <summary>
    /// The port the API answers on, the only port the plugin talks to.
    /// </summary>
    public const int Port = 443;
}
