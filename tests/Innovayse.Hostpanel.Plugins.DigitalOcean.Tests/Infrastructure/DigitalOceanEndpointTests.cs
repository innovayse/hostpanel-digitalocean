using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Tests.Infrastructure;

/// <summary>
/// Where the plugin sends its requests and how it signs them.
/// </summary>
public sealed class DigitalOceanEndpointTests
{
    /// <summary>
    /// Builds a saved server.
    /// </summary>
    /// <param name="host">The host name.</param>
    /// <param name="port">The port, or <see langword="null"/>.</param>
    /// <param name="useSsl">The SSL setting.</param>
    /// <param name="token">The token, or <see langword="null"/>.</param>
    /// <returns>The server.</returns>
    private static PanelServerConnection Saved(
        string host = ProviderHarness.Host,
        int? port = null,
        bool useSsl = true,
        string? token = FakeDigitalOcean.Token)
    {
        return new PanelServerConnection(7, "cloud-one", host, null, port, useSsl, null, null, token);
    }

    /// <summary>
    /// A server saved with SSL and a token gets an HTTPS address on the default port.
    /// </summary>
    [Fact]
    public void TryCreate_Usable_BuildsAnHttpsAddress()
    {
        var endpoint = DigitalOceanEndpoint.TryCreate(Saved());

        Assert.NotNull(endpoint);
        Assert.Equal("https", endpoint.BaseAddress.Scheme);
        Assert.Equal(ProviderHarness.Host, endpoint.BaseAddress.Host);
        Assert.Equal(443, endpoint.BaseAddress.Port);
    }

    /// <summary>
    /// A saved port is honoured.
    /// </summary>
    [Fact]
    public void TryCreate_WithPort_UsesIt()
    {
        var endpoint = DigitalOceanEndpoint.TryCreate(Saved(port: 8443));

        Assert.Equal(8443, endpoint?.BaseAddress.Port);
    }

    /// <summary>
    /// A record that cannot be used gets no endpoint: no token, a space or a control character in it, no SSL, a bad
    /// host name or a bad port.
    /// </summary>
    /// <param name="host">The host name.</param>
    /// <param name="port">The port.</param>
    /// <param name="useSsl">The SSL setting.</param>
    /// <param name="token">The token.</param>
    [Theory]
    [InlineData(ProviderHarness.Host, null, true, null)]
    [InlineData(ProviderHarness.Host, null, true, "")]
    [InlineData(ProviderHarness.Host, null, true, "two words")]
    [InlineData(ProviderHarness.Host, null, true, "line\nbreak")]
    [InlineData(ProviderHarness.Host, null, false, FakeDigitalOcean.Token)]
    [InlineData("", null, true, FakeDigitalOcean.Token)]
    [InlineData("bad host name", null, true, FakeDigitalOcean.Token)]
    [InlineData(ProviderHarness.Host, 0, true, FakeDigitalOcean.Token)]
    [InlineData(ProviderHarness.Host, 70000, true, FakeDigitalOcean.Token)]
    public void TryCreate_Unusable_GivesNothing(string host, int? port, bool useSsl, string? token)
    {
        Assert.Null(DigitalOceanEndpoint.TryCreate(Saved(host, port, useSsl, token)));
    }

    /// <summary>
    /// An address carries the version, the path and the escaped arguments, and never the token.
    /// </summary>
    [Fact]
    public void Resolve_BuildsTheAddress()
    {
        var endpoint = DigitalOceanEndpoint.TryCreate(Saved());

        var address = endpoint?.Resolve("droplets", [new KeyValuePair<string, string>("tag_name", "a b&c")]);

        Assert.Equal($"https://{ProviderHarness.Host}/v2/droplets?tag_name=a%20b%26c", address?.AbsoluteUri);
        Assert.DoesNotContain(FakeDigitalOcean.Token, address?.AbsoluteUri, StringComparison.Ordinal);
    }

    /// <summary>
    /// The authorization is a bearer header, and the text of the endpoint does not show the token.
    /// </summary>
    [Fact]
    public void Authorization_IsABearerHeaderAndToStringHidesTheToken()
    {
        var endpoint = DigitalOceanEndpoint.TryCreate(Saved());

        Assert.Equal("Bearer " + FakeDigitalOcean.Token, endpoint?.Authorization().ToString());
        Assert.DoesNotContain(FakeDigitalOcean.Token, endpoint?.ToString(), StringComparison.Ordinal);
    }
}
