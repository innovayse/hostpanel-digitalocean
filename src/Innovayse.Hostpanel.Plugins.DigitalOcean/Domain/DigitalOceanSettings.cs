using System.Globalization;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;

/// <summary>
/// The operator's settings of the plugin, read once per call. Every flag has a default, so a plugin saved before a
/// setting existed keeps behaving as it did.
/// </summary>
/// <param name="Region">The slug of the region new droplets are created in, or <see langword="null"/>.</param>
/// <param name="Droplet">The options every new droplet is created with.</param>
/// <param name="ResizeDisk">
/// Whether a plan change also grows the disk to the size of the new plan, which cannot be undone.
/// </param>
internal sealed record DigitalOceanSettings(string? Region, DigitalOceanDropletOptions Droplet, bool ResizeDisk)
{
    /// <summary>
    /// Reads the settings from the raw text the host stored.
    /// </summary>
    /// <param name="region">The region setting, or <see langword="null"/>.</param>
    /// <param name="ipv6">The IPv6 flag, or <see langword="null"/> or empty for its default (on).</param>
    /// <param name="monitoring">The monitoring flag, or <see langword="null"/> or empty for its default (on).</param>
    /// <param name="backups">The backups flag, or <see langword="null"/> or empty for its default (off).</param>
    /// <param name="vpcUuid">The private network id, or <see langword="null"/> or empty for none.</param>
    /// <param name="resizeDisk">The disk growth flag, or <see langword="null"/> or empty for its default (on).</param>
    /// <returns>
    /// The settings, or <see langword="null"/> when a flag is neither <c>true</c> nor <c>false</c> or the network id is
    /// not a UUID, so a half understood configuration never reaches the platform.
    /// </returns>
    public static DigitalOceanSettings? Read(
        string? region,
        string? ipv6,
        string? monitoring,
        string? backups,
        string? vpcUuid,
        string? resizeDisk)
    {
        if (!TryFlag(ipv6, true, out var ipv6On)
            || !TryFlag(monitoring, true, out var monitoringOn)
            || !TryFlag(backups, false, out var backupsOn)
            || !TryFlag(resizeDisk, true, out var resizeOn)
            || !TryVpc(vpcUuid, null, out var vpc))
        {
            return null;
        }

        return new DigitalOceanSettings(
            string.IsNullOrWhiteSpace(region) ? null : region.Trim(),
            new DigitalOceanDropletOptions(ipv6On, monitoringOn, backupsOn, vpc),
            resizeOn);
    }

    /// <summary>
    /// Applies the location the host chose for one create: it replaces the region setting, and the create checks it
    /// like the setting, so a value that is not a slug is refused before any request.
    /// </summary>
    /// <param name="locationId">The location id the host sent, or <see langword="null"/> to keep the region setting.</param>
    /// <returns>The settings with the region of the location.</returns>
    public DigitalOceanSettings WithLocation(string? locationId)
    {
        return locationId is null ? this : this with { Region = locationId.Trim() };
    }

    /// <summary>
    /// Lays the per product choices of the host over these settings. A choice the product makes wins over the plugin
    /// wide setting of the same name, and a choice it leaves out, or leaves empty, keeps the setting. The same rules
    /// decide whether a value is usable as for a setting, so a flag or a network id is validated in one place.
    /// </summary>
    /// <param name="options">
    /// The choices the host stores next to the plan, by <see cref="DigitalOceanOptionNames"/>, or
    /// <see langword="null"/> when the product has none. A name the plugin does not know is ignored.
    /// </param>
    /// <returns>
    /// The settings with the choices applied, or <see langword="null"/> when a choice is a flag that is neither
    /// <c>true</c> nor <c>false</c> or a network id that is not a UUID, so a half understood choice never reaches the
    /// platform.
    /// </returns>
    public DigitalOceanSettings? WithOptions(IReadOnlyDictionary<string, string>? options)
    {
        if (options is null)
        {
            return this;
        }

        var current = Droplet;
        options.TryGetValue(DigitalOceanOptionNames.Ipv6, out var ipv6);
        options.TryGetValue(DigitalOceanOptionNames.Monitoring, out var monitoring);
        options.TryGetValue(DigitalOceanOptionNames.Backups, out var backups);
        options.TryGetValue(DigitalOceanOptionNames.VpcUuid, out var vpcUuid);
        options.TryGetValue(DigitalOceanOptionNames.ResizeDisk, out var resizeDisk);
        if (!TryFlag(ipv6, current.Ipv6, out var ipv6On)
            || !TryFlag(monitoring, current.Monitoring, out var monitoringOn)
            || !TryFlag(backups, current.Backups, out var backupsOn)
            || !TryFlag(resizeDisk, ResizeDisk, out var resizeOn)
            || !TryVpc(vpcUuid, current.VpcUuid, out var vpc))
        {
            return null;
        }

        return this with
        {
            Droplet = new DigitalOceanDropletOptions(ipv6On, monitoringOn, backupsOn, vpc),
            ResizeDisk = resizeOn,
        };
    }

    /// <summary>
    /// Reads one boolean setting.
    /// </summary>
    /// <param name="text">The stored text.</param>
    /// <param name="fallback">The value of a setting that is not set.</param>
    /// <param name="value">The value when the text is usable.</param>
    /// <returns><see langword="true"/> when the text is empty or is exactly <c>true</c> or <c>false</c>.</returns>
    private static bool TryFlag(string? text, bool fallback, out bool value)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            value = fallback;
            return true;
        }

        return bool.TryParse(text.Trim(), out value);
    }

    /// <summary>
    /// Reads the private network id.
    /// </summary>
    /// <param name="text">The stored text.</param>
    /// <param name="fallback">The id of a network that is not set, or <see langword="null"/> for none.</param>
    /// <param name="vpc">The id in its canonical lower case form, or the fallback when the text is empty.</param>
    /// <returns><see langword="true"/> when the text is empty or is a UUID.</returns>
    private static bool TryVpc(string? text, string? fallback, out string? vpc)
    {
        vpc = fallback;
        if (string.IsNullOrWhiteSpace(text))
        {
            return true;
        }

        if (!Guid.TryParseExact(text.Trim(), "D", out var parsed))
        {
            return false;
        }

        vpc = parsed.ToString("D", CultureInfo.InvariantCulture);
        return true;
    }
}
