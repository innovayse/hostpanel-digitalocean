using System.Globalization;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Enums;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Dtos;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure;

/// <summary>
/// The one place the platform's JSON shapes become Domain types. A member the plugin cannot do without (a droplet's id,
/// name or size) that is missing means the answer is not the platform's, and is thrown instead of guessed.
/// </summary>
internal static class DigitalOceanWireMapper
{
    /// <summary>
    /// The status word of an image that can be installed.
    /// </summary>
    private const string AvailableImage = "available";

    /// <summary>
    /// The type word of an image that is a snapshot, as opposed to an automatic backup.
    /// </summary>
    private const string SnapshotImage = "snapshot";

    /// <summary>
    /// The number of members in a sample: the time and the value.
    /// </summary>
    private const int SampleLength = 2;

    /// <summary>
    /// The position of the value in a sample.
    /// </summary>
    private const int ValueIndex = 1;

    /// <summary>
    /// Maps a droplet.
    /// </summary>
    /// <param name="wire">
    /// The droplet as the platform described it, or <see langword="null"/> when the answer held none.
    /// </param>
    /// <returns>The droplet.</returns>
    /// <exception cref="DigitalOceanApiException">The droplet, its id, its name or its size is missing.</exception>
    public static DigitalOceanDroplet ToDroplet(DigitalOceanDropletWire? wire)
    {
        if (wire is null || wire.Id <= 0 || string.IsNullOrEmpty(wire.Name) || string.IsNullOrEmpty(wire.SizeSlug))
        {
            throw new DigitalOceanApiException(
                DigitalOceanApiFailureKind.InvalidAnswer,
                "the answer holds a droplet without an id, a name or a size");
        }

        return new DigitalOceanDroplet(
            wire.Id,
            wire.Name,
            DigitalOceanDropletStatuses.Parse(wire.Status),
            wire.SizeSlug,
            wire.Tags ?? [],
            wire.Locked ?? false,
            FirstPublic(wire.Networks?.V4, DigitalOceanAddresses.Ipv4),
            FirstPublic(wire.Networks?.V6, DigitalOceanAddresses.Ipv6),
            DigitalOceanSizes.MegabytesToBytes(wire.Memory),
            DigitalOceanSizes.GigabytesToBytes(wire.Disk),
            DigitalOceanSizes.TerabytesToBytes(wire.Size?.Transfer));
    }

    /// <summary>
    /// Maps a size to a plan.
    /// </summary>
    /// <param name="wire">The size.</param>
    /// <param name="region">
    /// The slug of the region the plan must be offered in, or <see langword="null"/> for every region.
    /// </param>
    /// <returns>
    /// The plan, or <see langword="null"/> for a size without a slug, one that cannot be ordered, or one the region
    /// does not offer (a size that does not name its regions is not trusted to be offered anywhere).
    /// </returns>
    public static VirtualServerPlan? ToPlan(DigitalOceanSizeWire wire, string? region)
    {
        if (string.IsNullOrEmpty(wire.Slug) || wire.Available is not true)
        {
            return null;
        }

        if (region is not null && wire.Regions?.Contains(region, StringComparer.Ordinal) is not true)
        {
            return null;
        }

        return new VirtualServerPlan(
            wire.Slug,
            wire.Vcpus,
            DigitalOceanSizes.MegabytesToBytes(wire.Memory),
            DigitalOceanSizes.GigabytesToBytes(wire.Disk));
    }

    /// <summary>
    /// Maps a distribution image. Its slug is its id: the slug is what a create and a rebuild take, and it stays valid
    /// when the platform replaces the image by a newer build.
    /// </summary>
    /// <param name="wire">The image.</param>
    /// <returns>
    /// The image, or <see langword="null"/> for an image without a slug, a private one, or an unavailable one.
    /// </returns>
    public static VirtualServerImage? ToImage(DigitalOceanImageWire wire)
    {
        if (string.IsNullOrEmpty(wire.Slug) || wire.Public is not true || wire.Status != AvailableImage)
        {
            return null;
        }

        return new VirtualServerImage(wire.Slug, DisplayName(wire));
    }

    /// <summary>
    /// Maps a page of droplets.
    /// </summary>
    /// <param name="wire">The answer.</param>
    /// <param name="page">The number of the page the answer is for.</param>
    /// <returns>The page.</returns>
    public static DigitalOceanPage<DigitalOceanDroplet> ToDropletPage(DigitalOceanDropletsWire wire, int page)
    {
        var droplets = (wire.Droplets ?? []).Select(ToDroplet).ToList();
        return new DigitalOceanPage<DigitalOceanDroplet>(droplets, NextPage(wire.Links, page), wire.Meta?.Total);
    }

    /// <summary>
    /// Maps a page of sizes to plans, leaving out the ones that cannot be ordered.
    /// </summary>
    /// <param name="wire">The answer.</param>
    /// <param name="page">The number of the page the answer is for.</param>
    /// <param name="region">
    /// The slug of the region the plans must be offered in, or <see langword="null"/> for every region.
    /// </param>
    /// <returns>The page.</returns>
    public static DigitalOceanPage<VirtualServerPlan> ToPlanPage(DigitalOceanSizesWire wire, int page, string? region)
    {
        var plans = (wire.Sizes ?? []).Select(size => ToPlan(size, region)).OfType<VirtualServerPlan>().ToList();
        return new DigitalOceanPage<VirtualServerPlan>(plans, NextPage(wire.Links, page), wire.Meta?.Total);
    }

    /// <summary>
    /// Maps a region to a location without its plans, leaving it out unless new droplets can be created in it and it has
    /// a slug and a name. DigitalOcean gives no country or city for a region, so neither is set.
    /// </summary>
    /// <param name="wire">The region.</param>
    /// <returns>The location, or <see langword="null"/> for a region the plugin leaves out.</returns>
    public static VirtualServerLocation? ToLocation(DigitalOceanRegionWire wire)
    {
        if (wire.Slug is not { } slug
            || !DigitalOceanSlugs.IsValid(slug)
            || string.IsNullOrWhiteSpace(wire.Name)
            || wire.Available is not true)
        {
            return null;
        }

        return new VirtualServerLocation(slug, wire.Name, null, null, null);
    }

    /// <summary>
    /// Maps a page of regions, leaving out the ones <see cref="ToLocation"/> leaves out.
    /// </summary>
    /// <param name="wire">The answer.</param>
    /// <param name="page">The number of the page the answer is for.</param>
    /// <returns>The page.</returns>
    public static DigitalOceanPage<VirtualServerLocation> ToLocationPage(DigitalOceanRegionsWire wire, int page)
    {
        var locations = (wire.Regions ?? []).Select(ToLocation).OfType<VirtualServerLocation>().ToList();
        return new DigitalOceanPage<VirtualServerLocation>(locations, NextPage(wire.Links, page), wire.Meta?.Total);
    }

    /// <summary>
    /// Maps a page of sizes as the platform describes them, so the regions of each size can be matched later.
    /// </summary>
    /// <param name="wire">The answer.</param>
    /// <param name="page">The number of the page the answer is for.</param>
    /// <returns>The page.</returns>
    public static DigitalOceanPage<DigitalOceanSizeWire> ToSizeWirePage(DigitalOceanSizesWire wire, int page)
    {
        return new DigitalOceanPage<DigitalOceanSizeWire>(
            (wire.Sizes ?? []).OfType<DigitalOceanSizeWire>().ToList(),
            NextPage(wire.Links, page),
            wire.Meta?.Total);
    }

    /// <summary>
    /// Maps a page of images, leaving out the ones that cannot be installed.
    /// </summary>
    /// <param name="wire">The answer.</param>
    /// <param name="page">The number of the page the answer is for.</param>
    /// <returns>The page.</returns>
    public static DigitalOceanPage<VirtualServerImage> ToImagePage(DigitalOceanImagesWire wire, int page)
    {
        var images = (wire.Images ?? []).Select(ToImage).OfType<VirtualServerImage>().ToList();
        return new DigitalOceanPage<VirtualServerImage>(images, NextPage(wire.Links, page), wire.Meta?.Total);
    }

    /// <summary>
    /// Maps an image of the list of the snapshots of a droplet.
    /// </summary>
    /// <param name="wire">The image.</param>
    /// <returns>
    /// The snapshot, or <see langword="null"/> for a backup, an image without an id or a name, or one of another kind,
    /// so the host never sees an entry it could not send back.
    /// </returns>
    public static DigitalOceanSnapshot? ToSnapshot(DigitalOceanSnapshotWire wire)
    {
        if (wire.Type != SnapshotImage || wire.Id <= 0 || string.IsNullOrWhiteSpace(wire.Name))
        {
            return null;
        }

        var created = DateTimeOffset.TryParse(
            wire.CreatedAt,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal,
            out var createdAt);
        return new DigitalOceanSnapshot(
            wire.Id,
            wire.Name,
            created ? createdAt : null,
            DigitalOceanSizes.FractionalGigabytesToBytes(wire.SizeGigabytes));
    }

    /// <summary>
    /// Maps a page of the images of a droplet to its snapshots, leaving out the backups.
    /// </summary>
    /// <param name="wire">The answer.</param>
    /// <param name="page">The number of the page the answer is for.</param>
    /// <returns>The page.</returns>
    public static DigitalOceanPage<DigitalOceanSnapshot> ToSnapshotPage(DigitalOceanSnapshotsWire wire, int page)
    {
        var snapshots = (wire.Snapshots ?? []).Select(ToSnapshot).OfType<DigitalOceanSnapshot>().ToList();
        return new DigitalOceanPage<DigitalOceanSnapshot>(snapshots, NextPage(wire.Links, page), wire.Meta?.Total);
    }

    /// <summary>
    /// Picks the rebuilds out of the recent actions of a droplet, keeping the order of the answer.
    /// </summary>
    /// <param name="wire">The answer.</param>
    /// <param name="since">The moment from which a rebuild counts.</param>
    /// <returns>
    /// The rebuilds that started at or after the moment. A rebuild whose start time cannot be read is kept, because
    /// a rebuild that may be the one asked for is never passed over.
    /// </returns>
    public static IReadOnlyList<DigitalOceanStartedAction> ToRebuilds(
        DigitalOceanActionsWire wire,
        DateTimeOffset since)
    {
        return (wire.Actions ?? [])
            .Where(action => action.Id > 0
                && action.Type == DigitalOceanActionTypes.Rebuild
                && (!DateTimeOffset.TryParse(
                        action.StartedAt,
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.AssumeUniversal,
                        out var startedAt)
                    || startedAt >= since))
            .Select(action => new DigitalOceanStartedAction(action.Id, DigitalOceanActionStates.Parse(action.Status)))
            .ToList();
    }

    /// <summary>
    /// Maps a metrics answer to its series, keeping the first and the last sample of each. A series with no readable
    /// sample at either end is left out, so a figure that cannot be read is absent rather than guessed.
    /// </summary>
    /// <param name="wire">The answer.</param>
    /// <param name="labelName">The name of the label that tells the series apart, such as <c>mode</c>.</param>
    /// <returns>The series; empty when the answer holds none.</returns>
    public static IReadOnlyList<DigitalOceanMetricSeries> ToSeries(DigitalOceanMetricsWire wire, string labelName)
    {
        var series = new List<DigitalOceanMetricSeries>();
        foreach (var item in wire.Data?.Result ?? [])
        {
            if (item.Values is { Count: > 0 } samples
                && SampleOf(samples[0]) is { } first
                && SampleOf(samples[^1]) is { } last)
            {
                series.Add(new DigitalOceanMetricSeries(item.Metric?.GetValueOrDefault(labelName), first, last));
            }
        }

        return series;
    }

    /// <summary>
    /// Reads the value of one sample, a pair of a time and the value as text.
    /// </summary>
    /// <param name="sample">The pair.</param>
    /// <returns>The value, or <see langword="null"/> when the pair is not a time and a number as text.</returns>
    private static double? SampleOf(IReadOnlyList<JsonElement> sample)
    {
        if (sample.Count != SampleLength || sample[ValueIndex].ValueKind != JsonValueKind.String)
        {
            return null;
        }

        var parsed = double.TryParse(
            sample[ValueIndex].GetString(),
            NumberStyles.Float,
            CultureInfo.InvariantCulture,
            out var value);
        return parsed && double.IsFinite(value) ? value : null;
    }

    /// <summary>
    /// Works out the number of the next page. The plugin builds its own page numbers, so it only asks whether the
    /// platform links a next page.
    /// </summary>
    /// <param name="links">The links of the answer, or <see langword="null"/>.</param>
    /// <param name="page">The number of the page the answer is for.</param>
    /// <returns>The number of the next page, or <see langword="null"/> on the last page.</returns>
    public static int? NextPage(DigitalOceanLinksWire? links, int page)
    {
        return string.IsNullOrEmpty(links?.Pages?.Next) ? null : page + 1;
    }

    /// <summary>
    /// Picks the first public address of a network list that parses as an address.
    /// </summary>
    /// <param name="networks">The addresses of one family, or <see langword="null"/>.</param>
    /// <param name="parse">Reads one address, giving <see langword="null"/> for text that is not one.</param>
    /// <returns>The address, or <see langword="null"/> when the droplet has no public one yet.</returns>
    private static string? FirstPublic(IReadOnlyList<DigitalOceanNetworkWire>? networks, Func<string?, string?> parse)
    {
        return (networks ?? [])
            .Where(network => network.Type == DigitalOceanAddresses.PublicType)
            .Select(network => parse(network.IpAddress))
            .FirstOrDefault(address => address is not null);
    }

    /// <summary>
    /// Builds the name an admin picks an image by: the distribution and its version, or the version alone.
    /// </summary>
    /// <param name="wire">The image, which has a slug.</param>
    /// <returns>The display name; the slug when the platform names the image nothing else.</returns>
    private static string DisplayName(DigitalOceanImageWire wire)
    {
        var parts = new[] { wire.Distribution, wire.Name }.Where(part => !string.IsNullOrWhiteSpace(part));
        var name = string.Join(' ', parts);
        return name.Length == 0 ? wire.Slug ?? string.Empty : name;
    }
}
