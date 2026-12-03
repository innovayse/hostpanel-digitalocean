using System.Text.Json;
using System.Text.Json.Serialization;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Manifest;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Store;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Application;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Tests;

/// <summary>
/// The shipped <c>plugin.json</c>: it must read as the SDK's manifest and agree with the code.
/// </summary>
public sealed class PluginManifestTests
{
    /// <summary>
    /// Reads the manifest the way the SDK types describe it: camelCase names, enum names in any case.
    /// </summary>
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>
    /// Loads the manifest as written in the repository.
    /// </summary>
    /// <returns>The manifest.</returns>
    private static PluginManifest Load()
    {
        return JsonSerializer.Deserialize<PluginManifest>(RepositoryFiles.ReadManifestText(), Options)
            ?? throw new InvalidOperationException("The manifest is empty.");
    }

    /// <summary>
    /// The manifest declares version 2, a provisioning plugin owned by Innovayse, and the id the provider names.
    /// </summary>
    [Fact]
    public void Manifest_DeclaresAV2ProvisioningPlugin()
    {
        var manifest = Load();

        Assert.Equal(2, manifest.ManifestVersion);
        Assert.Equal(PluginType.Provisioning, manifest.Type);
        Assert.Equal(DigitalOceanProvisioningProvider.PluginId, manifest.Id);
        Assert.Equal("digitalocean", manifest.Id);
        Assert.Matches("^[a-z0-9-]{1,64}$", manifest.Id);
        Assert.Equal("Innovayse", manifest.Author);
        Assert.Equal("1.0", manifest.SdkVersion);
        Assert.True(manifest.ShowInIntegrations);
    }

    /// <summary>
    /// The manifest promises the capabilities the provider implements, and none it does not (no backups and no console:
    /// DigitalOcean backups are switched on or off as a whole, not taken or deleted one by one, and its API has no
    /// console address), and lists a well formed server module, as the host requires.
    /// </summary>
    [Fact]
    public void Manifest_DeclaresTheVirtualServerCapabilitiesAndAServerModule()
    {
        var manifest = Load();

        Assert.Equal(
            [
                PluginCapabilities.VirtualServer,
                PluginCapabilities.VirtualServerList,
                PluginCapabilities.VirtualServerLocations,
                PluginCapabilities.VirtualServerSnapshots,
                PluginCapabilities.VirtualServerFirewall,
            ],
            manifest.Capabilities.ToArray());
        Assert.DoesNotContain(PluginCapabilities.VirtualServerBackups, manifest.Capabilities);
        Assert.DoesNotContain(PluginCapabilities.VirtualServerConsole, manifest.Capabilities);
        Assert.Equal(["digitalocean"], manifest.ServerModules.ToArray());
        Assert.Empty(PluginServerModules.Validate(manifest.ServerModules));
    }

    /// <summary>
    /// The entry point names the provider class, which implements exactly the interfaces the capabilities promise and
    /// no panel contract.
    /// </summary>
    [Fact]
    public void Manifest_EntryPointIsTheVirtualServerProvider()
    {
        var type = typeof(DigitalOceanProvisioningProvider).Assembly.GetType(Load().EntryPoint);

        Assert.Equal(typeof(DigitalOceanProvisioningProvider), type);
        Assert.True(typeof(IVirtualServerPlugin).IsAssignableFrom(type));
        Assert.True(typeof(IVirtualServerListPlugin).IsAssignableFrom(type));
        Assert.True(typeof(IVirtualServerLocationPlugin).IsAssignableFrom(type));
        Assert.True(typeof(IVirtualServerSnapshotPlugin).IsAssignableFrom(type));
        Assert.True(typeof(IVirtualServerFirewallPlugin).IsAssignableFrom(type));
        Assert.False(typeof(IVirtualServerBackupPlugin).IsAssignableFrom(type));
        Assert.True(typeof(IProvisioningPlugin).IsAssignableFrom(type));
        Assert.False(typeof(IProvisioningPanelPlugin).IsAssignableFrom(type));
    }

    /// <summary>
    /// The provider has the one public constructor the host activates, and it takes the configuration and the transport
    /// the host always hands over, and the plugin store its state lives in.
    /// </summary>
    [Fact]
    public void Provider_HasOnePublicConstructorThatTakesTheConfigurationTheTransportAndTheStore()
    {
        var constructor = Assert.Single(typeof(DigitalOceanProvisioningProvider).GetConstructors());

        Assert.Contains(constructor.GetParameters(), parameter => parameter.ParameterType.Name == "IConfiguration");
        Assert.Contains(constructor.GetParameters(), parameter => parameter.ParameterType == typeof(IPanelTransport));
        Assert.Contains(constructor.GetParameters(), parameter => parameter.ParameterType == typeof(IPluginStore));
    }

    /// <summary>
    /// The manifest declares exactly the settings the code reads, under the keys of <c>DigitalOceanConfigKeys</c>:
    /// the region is required, every option is optional, and the flags default to what the plugin always did.
    /// </summary>
    [Fact]
    public void Manifest_DeclaresTheSettingsTheCodeReads()
    {
        var settings = Load().GetSettings().ToDictionary(setting => setting.Key);

        Assert.Equal(
            [
                DigitalOceanConfigKeys.Region,
                DigitalOceanConfigKeys.Ipv6,
                DigitalOceanConfigKeys.Monitoring,
                DigitalOceanConfigKeys.Backups,
                DigitalOceanConfigKeys.VpcUuid,
                DigitalOceanConfigKeys.ResizeDisk,
            ],
            Load().GetSettings().Select(setting => setting.Key).ToArray());
        Assert.Equal(PluginSettingType.Text, settings[DigitalOceanConfigKeys.Region].Type);
        Assert.True(settings[DigitalOceanConfigKeys.Region].Required);
        Assert.Equal(PluginSettingType.Text, settings[DigitalOceanConfigKeys.VpcUuid].Type);
        Assert.All(
            settings.Values.Where(setting => setting.Key != DigitalOceanConfigKeys.Region),
            setting => Assert.False(setting.Required));
    }

    /// <summary>
    /// The flags are boolean settings whose defaults match what the code assumes for a setting that was never saved.
    /// </summary>
    [Fact]
    public void Manifest_FlagSettings_AreBooleansWithTheDefaultsOfTheCode()
    {
        var settings = Load().GetSettings().ToDictionary(setting => setting.Key);
        var defaults = DigitalOceanSettings.Read("fra1", null, null, null, null, null)
            ?? throw new InvalidOperationException("The defaults do not read.");

        (string Key, bool Expected)[] flags =
        [
            (DigitalOceanConfigKeys.Ipv6, defaults.Droplet.Ipv6),
            (DigitalOceanConfigKeys.Monitoring, defaults.Droplet.Monitoring),
            (DigitalOceanConfigKeys.Backups, defaults.Droplet.Backups),
            (DigitalOceanConfigKeys.ResizeDisk, defaults.ResizeDisk),
        ];
        foreach (var (key, expected) in flags)
        {
            Assert.Equal(PluginSettingType.Boolean, settings[key].Type);
            Assert.Equal(expected.ToString().ToLowerInvariant(), settings[key].Default);
        }
    }

    /// <summary>
    /// The plugin uses members of the SDK that only a host from 0.12.0, the first to ship SDK 3.19.0, fills (the product options, the pending
    /// outcome, the location catalogue and the location of a create), so the manifest does not offer it to an older host.
    /// </summary>
    [Fact]
    public void Manifest_RequiresAHostThatFillsTheSdkAdditions()
    {
        Assert.True(Version.Parse(Load().MinHostVersion ?? "0.0.0") >= new Version(0, 11, 0));
    }

    /// <summary>
    /// The manifest version equals the assembly version, so a release cannot ship a stale manifest.
    /// </summary>
    [Fact]
    public void Manifest_VersionMatchesTheAssembly()
    {
        var assemblyVersion = typeof(DigitalOceanProvisioningProvider).Assembly.GetName().Version
            ?? throw new InvalidOperationException("The assembly has no version.");

        Assert.Equal(
            Version.Parse(Load().Version),
            new Version(assemblyVersion.Major, assemblyVersion.Minor, assemblyVersion.Build));
    }

    /// <summary>
    /// The plugin compiles against the SDK major the host requires.
    /// </summary>
    [Fact]
    public void Plugin_IsBuiltAgainstSdkThree()
    {
        var sdk = typeof(DigitalOceanProvisioningProvider).Assembly
            .GetReferencedAssemblies()
            .Single(name => name.Name == "Hostpanel.Sdk");

        Assert.Equal(3, sdk.Version?.Major);
    }
}
