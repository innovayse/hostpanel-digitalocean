using System.Net.Http.Headers;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Configuration;

/// <summary>
/// Where the DigitalOcean API answers and the account token the plugin signs its requests with. The address is fixed to
/// <see cref="DigitalOceanConnectionDefaults.Host"/> on <see cref="DigitalOceanConnectionDefaults.Port"/>: a server
/// record that names any other host or port gets no endpoint, so the token is never sent anywhere else. The token goes
/// only in the authorization header, never in an address, and never appears in <see cref="ToString"/>. The plugin sends
/// a token over HTTPS only: a server saved without SSL gets no endpoint, so the token can never travel in clear text.
/// </summary>
internal sealed class DigitalOceanEndpoint
{
    /// <summary>
    /// The scheme of the authorization header.
    /// </summary>
    private const string BearerScheme = "Bearer";

    /// <summary>
    /// The separator between two query arguments.
    /// </summary>
    private const string ArgumentSeparator = "&";

    /// <summary>
    /// The separator between the name and the value of a query argument.
    /// </summary>
    private const string ValueSeparator = "=";

    /// <summary>
    /// The address of the API, which is the same for every account.
    /// </summary>
    private static readonly Uri ApiAddress = new UriBuilder(
        Uri.UriSchemeHttps,
        DigitalOceanConnectionDefaults.Host,
        DigitalOceanConnectionDefaults.Port).Uri;

    /// <summary>
    /// The token, kept private so only the header builder can read it.
    /// </summary>
    private readonly string _token;

    /// <summary>
    /// Initializes the endpoint.
    /// </summary>
    /// <param name="token">The account token.</param>
    private DigitalOceanEndpoint(string token)
    {
        _token = token;
    }

    /// <summary>
    /// Gets the address of the API, ending at its root.
    /// </summary>
    public Uri BaseAddress => ApiAddress;

    /// <summary>
    /// Builds the endpoint of a server the host saved.
    /// </summary>
    /// <param name="server">
    /// The server: host name, optional port, the SSL setting and the API token that holds the account token.
    /// </param>
    /// <returns>
    /// The endpoint, or <see langword="null"/> when there is no token, the token holds a space or a control character,
    /// the server is not saved with SSL, or the host name or the port is not that of DigitalOcean.
    /// </returns>
    public static DigitalOceanEndpoint? TryCreate(PanelServerConnection server)
    {
        if (!server.UseSsl || string.IsNullOrWhiteSpace(server.ApiToken) || HasBlankOrControl(server.ApiToken))
        {
            return null;
        }

        if (!string.Equals(server.Hostname, DigitalOceanConnectionDefaults.Host, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        if ((server.Port ?? DigitalOceanConnectionDefaults.Port) != DigitalOceanConnectionDefaults.Port)
        {
            return null;
        }

        return new DigitalOceanEndpoint(server.ApiToken);
    }

    /// <summary>
    /// Builds the address of a call.
    /// </summary>
    /// <param name="path">The path below the version segment, such as <c>droplets/42</c>.</param>
    /// <param name="query">The query arguments, holding every name and value in clear text.</param>
    /// <returns>The absolute address with the arguments escaped.</returns>
    public Uri Resolve(string path, IEnumerable<KeyValuePair<string, string>> query)
    {
        var text = string.Join(
            ArgumentSeparator,
            query.Select(pair => Uri.EscapeDataString(pair.Key) + ValueSeparator + Uri.EscapeDataString(pair.Value)));
        return new UriBuilder(BaseAddress) { Path = $"/{DigitalOceanPaths.Version}/{path}", Query = text }.Uri;
    }

    /// <summary>
    /// Builds the authorization header of a request.
    /// </summary>
    /// <returns>The bearer header; its value is a secret.</returns>
    public AuthenticationHeaderValue Authorization()
    {
        return new AuthenticationHeaderValue(BearerScheme, _token);
    }

    /// <summary>
    /// Describes the endpoint without its token, so a log line or a failed assertion cannot leak it.
    /// </summary>
    /// <returns>The description.</returns>
    public override string ToString()
    {
        return $"DigitalOceanEndpoint {{ BaseAddress = {BaseAddress}, Token = *** }}";
    }

    /// <summary>
    /// Tells whether a token holds a space or a control character, which no token does.
    /// </summary>
    /// <param name="token">The token.</param>
    /// <returns><see langword="true"/> when the token cannot be used in a header.</returns>
    private static bool HasBlankOrControl(string token)
    {
        return token.Any(character => char.IsWhiteSpace(character) || char.IsControl(character));
    }
}
