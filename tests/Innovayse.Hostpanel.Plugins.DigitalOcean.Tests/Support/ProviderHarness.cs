using System.Globalization;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Store;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Application;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Configuration;
using Microsoft.Extensions.Configuration;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Tests.Support;

/// <summary>
/// The provider wired the way the host wires it, with the real classes and only the outside faked: a fake DigitalOcean
/// behind a fake transport, a recording logger and a clock whose pauses take no time. It also builds the contexts the
/// tests send.
/// </summary>
internal sealed class ProviderHarness
{
    /// <summary>
    /// The root password every sample create asks for; synthetic.
    /// </summary>
    public const string SamplePassword = "Sample-pass-9154";

    /// <summary>
    /// The host name of the saved server: the real address of the API, which the fake platform answers behind the fake
    /// transport, so no request leaves the machine.
    /// </summary>
    public const string Host = "api.digitalocean.com";

    /// <summary>
    /// The region the plugin setting names by default.
    /// </summary>
    public const string Region = "fra1";

    /// <summary>
    /// The id of the service every sample context is for.
    /// </summary>
    public const int ServiceId = 42;

    /// <summary>
    /// The moment the stopped clock shows.
    /// </summary>
    public static readonly DateTimeOffset Now = new(2026, 11, 11, 9, 30, 0, TimeSpan.Zero);

    /// <summary>
    /// Initializes the harness with an empty account.
    /// </summary>
    /// <param name="region">The value of the region setting, or <see langword="null"/> to leave it unset.</param>
    /// <param name="settings">Further settings by key, such as <c>ipv6</c>, or <see langword="null"/> for none.</param>
    public ProviderHarness(string? region = Region, IReadOnlyDictionary<string, string?>? settings = null)
    {
        Clock = new ManualTimeProvider(Now);
        Cloud = new FakeDigitalOcean(Clock);
        Store = new InMemoryPluginStore();
        State = new DigitalOceanServiceState(Store);
        Transport = new FakePanelTransport(Cloud);
        Log = new RecordingLogger<DigitalOceanProvisioningProvider>();
        Provider = new DigitalOceanProvisioningProvider(Settings(region, settings), Log, Transport, Store, Clock);
    }

    /// <summary>
    /// Gets the fake DigitalOcean.
    /// </summary>
    public FakeDigitalOcean Cloud { get; }

    /// <summary>
    /// Gets the plugin store the provider keeps its state in.
    /// </summary>
    public InMemoryPluginStore Store { get; }

    /// <summary>
    /// Gets the state of the services as the provider reads it, over <see cref="Store"/>.
    /// </summary>
    public DigitalOceanServiceState State { get; }

    /// <summary>
    /// Gets the fake transport.
    /// </summary>
    public FakePanelTransport Transport { get; }

    /// <summary>
    /// Gets the logger the provider writes to.
    /// </summary>
    public RecordingLogger<DigitalOceanProvisioningProvider> Log { get; }

    /// <summary>
    /// Gets the clock, which counts the pauses.
    /// </summary>
    public ManualTimeProvider Clock { get; }

    /// <summary>
    /// Gets the provider under test.
    /// </summary>
    public DigitalOceanProvisioningProvider Provider { get; }

    /// <summary>
    /// Builds the configuration the host composes for the plugin.
    /// </summary>
    /// <param name="region">The value of the region setting, or <see langword="null"/> to leave it unset.</param>
    /// <param name="settings">Further settings by key, or <see langword="null"/> for none.</param>
    /// <returns>The configuration.</returns>
    public static IConfiguration Settings(string? region, IReadOnlyDictionary<string, string?>? settings = null)
    {
        var values = new Dictionary<string, string?>();
        if (region is not null)
        {
            values[SettingKey(DigitalOceanConfigKeys.Region)] = region;
        }

        foreach (var (key, value) in settings ?? new Dictionary<string, string?>())
        {
            values[SettingKey(key)] = value;
        }

        return new ConfigurationBuilder().AddInMemoryCollection(values).Build();
    }

    /// <summary>
    /// Builds the configuration key the host stores a setting of the plugin under.
    /// </summary>
    /// <param name="key">The key of the setting, as the manifest declares it.</param>
    /// <returns>The configuration key.</returns>
    private static string SettingKey(string key)
    {
        return $"integration:{DigitalOceanProvisioningProvider.PluginId}:{key}";
    }

    /// <summary>
    /// Builds the saved server of the fake, reached over HTTPS on the default port.
    /// </summary>
    /// <param name="token">The token to use; the fake accepts <see cref="FakeDigitalOcean.Token"/>.</param>
    /// <param name="useSsl">The server's SSL setting.</param>
    /// <param name="host">The host name of the record.</param>
    /// <param name="port">The port of the record, or <see langword="null"/> for none.</param>
    /// <returns>The server.</returns>
    public static PanelServerConnection Server(
        string? token = FakeDigitalOcean.Token,
        bool useSsl = true,
        string host = Host,
        int? port = null)
    {
        return new PanelServerConnection(7, "cloud-one", host, null, port, useSsl, null, null, token);
    }

    /// <summary>
    /// Builds the reference of a service.
    /// </summary>
    /// <param name="reference">The droplet's reference, or <see langword="null"/> for a create.</param>
    /// <returns>The service.</returns>
    public static PanelService Service(string? reference)
    {
        return new PanelService(ServiceId, reference);
    }

    /// <summary>
    /// Builds the context of an operation on one droplet.
    /// </summary>
    /// <param name="droplet">The droplet the context is for.</param>
    /// <returns>The context.</returns>
    public static PanelAccountContext On(FakeDroplet droplet)
    {
        return new PanelAccountContext(Server(), Service(droplet.Id.ToString(CultureInfo.InvariantCulture)));
    }

    /// <summary>
    /// Builds the context of an operation on a reference the platform does not hold.
    /// </summary>
    /// <returns>The context.</returns>
    public static PanelAccountContext OnUnknown()
    {
        return new PanelAccountContext(Server(), Service("999999"));
    }

    /// <summary>
    /// Builds a create for the sample client.
    /// </summary>
    /// <param name="name">The droplet name the host chose.</param>
    /// <param name="plan">The size slug.</param>
    /// <param name="image">The image slug.</param>
    /// <param name="sshKey">An SSH public key, or <see langword="null"/> for none.</param>
    /// <param name="password">The root password the host asks for.</param>
    /// <returns>The context.</returns>
    public static VirtualServerCreateContext Create(
        string name = "web-0142",
        string plan = "s-1vcpu-2gb",
        string image = "ubuntu-24-04-x64",
        string? sshKey = null,
        string password = SamplePassword)
    {
        return new VirtualServerCreateContext(
            Server(),
            Service(null),
            new PanelClientRef("client-1", "owner@example.test", "Sample Client"),
            new PanelPackage(plan),
            image,
            name,
            password,
            sshKey);
    }
}
