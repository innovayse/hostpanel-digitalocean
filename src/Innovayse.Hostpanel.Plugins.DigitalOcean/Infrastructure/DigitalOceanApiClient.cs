using System.Globalization;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Enums;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Dtos;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure;

/// <summary>
/// Calls one DigitalOcean account over the client the host's transport provides. Reads are GET; every change is a POST
/// or a DELETE with a JSON body, so no secret is ever in an address. A call that starts an action returns only after
/// the action ended; a clear, final refusal is a failed result, and any other unexpected answer is thrown (see
/// <see cref="DigitalOceanSender"/> and <see cref="DigitalOceanActionWaiter"/>). A power off asks the system to shut
/// down first and cuts the power only when that does not end.
/// </summary>
internal sealed class DigitalOceanApiClient : IDigitalOceanApi
{
    /// <summary>
    /// Sends the calls.
    /// </summary>
    private readonly DigitalOceanSender _sender;

    /// <summary>
    /// Waits for the actions the calls start.
    /// </summary>
    private readonly DigitalOceanActionWaiter _waiter;

    /// <summary>
    /// The clock the window of a metrics read ends on.
    /// </summary>
    private readonly TimeProvider _time;

    /// <summary>
    /// Initializes the client.
    /// </summary>
    /// <param name="http">The client created by the host's transport for this operation.</param>
    /// <param name="endpoint">Where the API answers and the token to sign with.</param>
    /// <param name="limits">How large an answer may be and how long a call may take.</param>
    /// <param name="time">The clock the deadline of a call and the waits for an action are measured on.</param>
    /// <param name="logger">Structured logger.</param>
    public DigitalOceanApiClient(
        HttpClient http,
        DigitalOceanEndpoint endpoint,
        DigitalOceanRequestLimits limits,
        TimeProvider time,
        ILogger logger)
    {
        _time = time;
        _sender = new DigitalOceanSender(http, endpoint, limits, time, logger);
        _waiter = new DigitalOceanActionWaiter(_sender, time);
    }

    /// <inheritdoc/>
    public async Task<DigitalOceanResult<DigitalOceanDroplet>> GetDropletAsync(long id, CancellationToken ct)
    {
        var call = DigitalOceanCall.Get(DigitalOceanOperations.GetDroplet, DigitalOceanPaths.Droplet(id), []);
        var reply = await _sender.SendAsync<DigitalOceanDropletEnvelopeWire>(call, ct);
        return reply.Failure is { } failure
            ? DigitalOceanResult<DigitalOceanDroplet>.Fail(failure)
            : DigitalOceanResult<DigitalOceanDroplet>.Accept(DigitalOceanWireMapper.ToDroplet(reply.Value.Droplet));
    }

    /// <inheritdoc/>
    public async Task<DigitalOceanResult<IReadOnlyList<DigitalOceanDroplet>>> ListServiceDropletsAsync(
        int serviceId,
        CancellationToken ct)
    {
        var droplets = await ReadAllAsync<DigitalOceanDropletsWire, DigitalOceanDroplet>(
            DigitalOceanOperations.FindDroplets,
            DigitalOceanPaths.Droplets,
            [Pair(DigitalOceanQuery.TagName, DigitalOceanTags.ForService(serviceId))],
            DigitalOceanWireMapper.ToDropletPage,
            ct);
        return droplets.Failure is { } failure
            ? DigitalOceanResult<IReadOnlyList<DigitalOceanDroplet>>.Fail(failure)
            : DigitalOceanResult<IReadOnlyList<DigitalOceanDroplet>>.Accept(
                droplets.Value.Where(droplet => DigitalOceanTags.IsOwnedBy(droplet.Tags, serviceId)).ToList());
    }

    /// <inheritdoc/>
    public async Task<DigitalOceanResult<DigitalOceanPage<DigitalOceanDroplet>>> ListDropletsAsync(
        int page,
        int perPage,
        CancellationToken ct)
    {
        var call = DigitalOceanCall.Get(
            DigitalOceanOperations.ListDroplets,
            DigitalOceanPaths.Droplets,
            PageQuery(page, perPage));
        var reply = await _sender.SendAsync<DigitalOceanDropletsWire>(call, ct);
        return reply.Failure is { } failure
            ? DigitalOceanResult<DigitalOceanPage<DigitalOceanDroplet>>.Fail(failure)
            : DigitalOceanResult<DigitalOceanPage<DigitalOceanDroplet>>.Accept(
                DigitalOceanWireMapper.ToDropletPage(reply.Value, page));
    }

    /// <inheritdoc/>
    public Task<DigitalOceanResult<IReadOnlyList<VirtualServerPlan>>> ListPlansAsync(
        string? region,
        CancellationToken ct)
    {
        return ReadAllAsync<DigitalOceanSizesWire, VirtualServerPlan>(
            DigitalOceanOperations.ListPlans,
            DigitalOceanPaths.Sizes,
            [],
            (wire, page) => DigitalOceanWireMapper.ToPlanPage(wire, page, region),
            ct);
    }

    /// <inheritdoc/>
    public async Task<DigitalOceanResult<IReadOnlyList<VirtualServerLocation>>> ListLocationsAsync(CancellationToken ct)
    {
        var regions = await ReadAllAsync<DigitalOceanRegionsWire, VirtualServerLocation>(
            DigitalOceanOperations.ListRegions,
            DigitalOceanPaths.Regions,
            [],
            DigitalOceanWireMapper.ToLocationPage,
            ct);
        if (regions.Failure is { } regionFailure)
        {
            return DigitalOceanResult<IReadOnlyList<VirtualServerLocation>>.Fail(regionFailure);
        }

        // A size names the regions that offer it, so the sizes are read once and matched against each region with the
        // same rule the plan list and the create use.
        var sizes = await ReadAllAsync<DigitalOceanSizesWire, DigitalOceanSizeWire>(
            DigitalOceanOperations.ListPlans,
            DigitalOceanPaths.Sizes,
            [],
            DigitalOceanWireMapper.ToSizeWirePage,
            ct);
        if (sizes.Failure is { } sizeFailure)
        {
            return DigitalOceanResult<IReadOnlyList<VirtualServerLocation>>.Fail(sizeFailure);
        }

        var locations = regions.Value
            .DistinctBy(location => location.Id)
            .Select(location => location with
            {
                AvailablePlans = sizes.Value
                    .Select(size => DigitalOceanWireMapper.ToPlan(size, location.Id))
                    .OfType<VirtualServerPlan>()
                    .Select(plan => plan.Name)
                    .Distinct(StringComparer.Ordinal)
                    .ToList(),
            })
            .ToList();
        return DigitalOceanResult<IReadOnlyList<VirtualServerLocation>>.Accept(locations);
    }

    /// <inheritdoc/>
    public async Task<DigitalOceanResult<VirtualServerPlan>> FindPlanAsync(
        string slug,
        string? region,
        CancellationToken ct)
    {
        var plans = await ListPlansAsync(region, ct);
        return PickOne(plans, plan => plan.Name == slug);
    }

    /// <inheritdoc/>
    public async Task<DigitalOceanResult<IReadOnlyList<VirtualServerImage>>> ListImagesAsync(CancellationToken ct)
    {
        var images = await ReadAllAsync<DigitalOceanImagesWire, VirtualServerImage>(
            DigitalOceanOperations.ListImages,
            DigitalOceanPaths.Images,
            [Pair(DigitalOceanQuery.Type, DigitalOceanQuery.TypeDistribution)],
            DigitalOceanWireMapper.ToImagePage,
            ct);
        return images.Failure is { } failure
            ? DigitalOceanResult<IReadOnlyList<VirtualServerImage>>.Fail(failure)
            : DigitalOceanResult<IReadOnlyList<VirtualServerImage>>.Accept(
                images.Value.DistinctBy(image => image.Id).ToList());
    }

    /// <inheritdoc/>
    public async Task<DigitalOceanResult<VirtualServerImage>> FindImageAsync(string slug, CancellationToken ct)
    {
        if (!DigitalOceanSlugs.IsValid(slug))
        {
            return DigitalOceanResult<VirtualServerImage>.Fail(DigitalOceanFailure.NotFound);
        }

        var call = DigitalOceanCall.Get(DigitalOceanOperations.GetImage, DigitalOceanPaths.Image(slug), []);
        var reply = await _sender.SendAsync<DigitalOceanImageEnvelopeWire>(call, ct);
        if (reply.Failure is { } failure)
        {
            return DigitalOceanResult<VirtualServerImage>.Fail(failure);
        }

        var image = reply.Value.Image is { } wire ? DigitalOceanWireMapper.ToImage(wire) : null;
        return image is not null && image.Id == slug
            ? DigitalOceanResult<VirtualServerImage>.Accept(image)
            : DigitalOceanResult<VirtualServerImage>.Fail(DigitalOceanFailure.NotFound);
    }

    /// <inheritdoc/>
    public async Task<DigitalOceanResult<DigitalOceanDroplet>> CreateDropletAsync(
        DigitalOceanNewDroplet droplet,
        CancellationToken ct)
    {
        var body = new DigitalOceanCreateDropletWire(
            droplet.Name,
            droplet.Region,
            droplet.SizeSlug,
            droplet.ImageSlug,
            [DigitalOceanTags.ForService(droplet.ServiceId)],
            droplet.Options.Ipv6,
            droplet.Options.Monitoring,
            droplet.Options.Backups,
            droplet.Options.VpcUuid,
            droplet.UserData);
        var call = DigitalOceanCall.Order(DigitalOceanOperations.CreateDroplet, DigitalOceanPaths.Droplets, body);
        var reply = await _sender.SendAsync<DigitalOceanCreateReplyWire>(call, ct);
        if (reply.Failure is { } failure)
        {
            return DigitalOceanResult<DigitalOceanDroplet>.Fail(failure);
        }

        var created = reply.Value.Droplet;
        var action = reply.Value.Links?.Actions?
            .FirstOrDefault(link => link.Rel == DigitalOceanActionTypes.CreateRelation);
        if (created is null || created.Id <= 0 || action is null || action.Id <= 0)
        {
            throw new DigitalOceanApiException(
                DigitalOceanApiFailureKind.InvalidAnswer,
                DigitalOceanOperations.CreateDroplet,
                "the answer holds no droplet or no action to wait for");
        }

        await _waiter.WaitAsync(action.Id, DigitalOceanActionState.InProgress, DigitalOceanPolling.Deadline, ct);
        return await _waiter.WaitUntilCreatedAsync(created.Id, ct);
    }

    /// <inheritdoc/>
    public Task<DigitalOceanResult<DigitalOceanDroplet>> WaitUntilCreatedAsync(long id, CancellationToken ct)
    {
        return _waiter.WaitUntilCreatedAsync(id, ct);
    }

    /// <inheritdoc/>
    public Task<DigitalOceanResult> PowerOnAsync(long id, CancellationToken ct)
    {
        return RunAsync(
            DigitalOceanOperations.PowerOn,
            id,
            new DigitalOceanPowerActionWire(DigitalOceanActionTypes.PowerOn),
            DigitalOceanPolling.Deadline,
            ct);
    }

    /// <inheritdoc/>
    public async Task<DigitalOceanResult> PowerOffAsync(long id, CancellationToken ct)
    {
        try
        {
            return await RunAsync(
                DigitalOceanOperations.Shutdown,
                id,
                new DigitalOceanPowerActionWire(DigitalOceanActionTypes.Shutdown),
                DigitalOceanPolling.Shutdown,
                ct);
        }
        catch (DigitalOceanApiException exception)
            when (exception.Kind is DigitalOceanApiFailureKind.ActionFailed
                or DigitalOceanApiFailureKind.ActionTimedOut)
        {
            // Only an action that ended in an error, or did not end within the shutdown limit, shows that the system
            // did not shut down by itself, so the power is cut. A call that timed out, could not reach the platform or
            // whose action could not be read says nothing about the shutdown: the outcome is unknown and is thrown.
            return await RunAsync(
                DigitalOceanOperations.PowerOff,
                id,
                new DigitalOceanPowerActionWire(DigitalOceanActionTypes.PowerOff),
                DigitalOceanPolling.Deadline,
                ct);
        }
    }

    /// <inheritdoc/>
    public Task<DigitalOceanResult> RebootAsync(long id, CancellationToken ct)
    {
        return RunAsync(
            DigitalOceanOperations.Reboot,
            id,
            new DigitalOceanPowerActionWire(DigitalOceanActionTypes.Reboot),
            DigitalOceanPolling.Deadline,
            ct);
    }

    /// <inheritdoc/>
    public Task<DigitalOceanResult> DeleteDropletAsync(long id, CancellationToken ct)
    {
        var call = DigitalOceanCall.Delete(DigitalOceanOperations.DeleteDroplet, DigitalOceanPaths.Droplet(id), null);
        return _sender.SendEmptyAsync(call, ct);
    }

    /// <inheritdoc/>
    public async Task<DigitalOceanResult<DigitalOceanReadings>> ReadReadingsAsync(long id, CancellationToken ct)
    {
        var end = _time.GetUtcNow();
        var window = new[]
        {
            Pair(DigitalOceanQuery.HostId, id.ToString(CultureInfo.InvariantCulture)),
            Pair(
                DigitalOceanQuery.Start,
                (end - DigitalOceanPolling.MetricsWindow).ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture)),
            Pair(DigitalOceanQuery.End, end.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture)),
        };

        var cpu = await ReadMetricsAsync(DigitalOceanOperations.ReadCpu, DigitalOceanPaths.CpuMetrics, window, ct);
        var total = await ReadMetricsAsync(
            DigitalOceanOperations.ReadMemoryTotal,
            DigitalOceanPaths.MemoryTotalMetrics,
            window,
            ct);
        var available = await ReadMetricsAsync(
            DigitalOceanOperations.ReadMemoryAvailable,
            DigitalOceanPaths.MemoryAvailableMetrics,
            window,
            ct);
        var modes = DigitalOceanWireMapper.ToSeries(cpu, DigitalOceanMetricLabels.Mode);
        var totals = DigitalOceanWireMapper.ToSeries(total, DigitalOceanMetricLabels.HostId);
        var availables = DigitalOceanWireMapper.ToSeries(available, DigitalOceanMetricLabels.HostId);
        return DigitalOceanResult<DigitalOceanReadings>.Accept(
            new DigitalOceanReadings(
                DigitalOceanMetrics.CpuPercent(modes),
                DigitalOceanMetrics.LatestBytes(totals),
                DigitalOceanMetrics.LatestBytes(availables)));
    }

    /// <inheritdoc/>
    public Task<DigitalOceanResult> ResizeAsync(long id, string sizeSlug, bool growDisk, CancellationToken ct)
    {
        return RunAsync(
            DigitalOceanOperations.Resize,
            id,
            new DigitalOceanResizeActionWire(DigitalOceanActionTypes.Resize, sizeSlug, growDisk),
            DigitalOceanPolling.Deadline,
            ct);
    }

    /// <inheritdoc/>
    public async Task<DigitalOceanResult<IReadOnlyList<DigitalOceanSnapshot>>> ListSnapshotsAsync(
        long id,
        CancellationToken ct)
    {
        var snapshots = await ReadAllAsync<DigitalOceanSnapshotsWire, DigitalOceanSnapshot>(
            DigitalOceanOperations.ListSnapshots,
            DigitalOceanPaths.DropletSnapshots(id),
            [],
            DigitalOceanWireMapper.ToSnapshotPage,
            ct);
        return snapshots.Failure is { } failure
            ? DigitalOceanResult<IReadOnlyList<DigitalOceanSnapshot>>.Fail(failure)
            : DigitalOceanResult<IReadOnlyList<DigitalOceanSnapshot>>.Accept(
                snapshots.Value.DistinctBy(snapshot => snapshot.Id).ToList());
    }

    /// <inheritdoc/>
    public Task<DigitalOceanResult<DigitalOceanStartedAction>> StartSnapshotAsync(
        long id,
        string name,
        CancellationToken ct)
    {
        return StartAsync(
            DigitalOceanOperations.CreateSnapshot,
            id,
            new DigitalOceanSnapshotActionWire(DigitalOceanActionTypes.Snapshot, name),
            ct);
    }

    /// <inheritdoc/>
    public Task<DigitalOceanResult<DigitalOceanStartedAction>> StartRebuildAsync(
        long id,
        long snapshotId,
        CancellationToken ct)
    {
        return StartAsync(
            DigitalOceanOperations.Rebuild,
            id,
            new DigitalOceanRebuildActionWire(DigitalOceanActionTypes.Rebuild, snapshotId),
            ct);
    }

    /// <inheritdoc/>
    public async Task<DigitalOceanResult<IReadOnlyList<DigitalOceanStartedAction>>> ListRebuildsAsync(
        long id,
        DateTimeOffset since,
        CancellationToken ct)
    {
        var call = DigitalOceanCall.Get(
            DigitalOceanOperations.ListActions,
            DigitalOceanPaths.DropletActions(id),
            PageQuery(DigitalOceanPaging.FirstPage, DigitalOceanPaging.PageSize));
        var reply = await _sender.SendAsync<DigitalOceanActionsWire>(call, ct);
        return reply.Failure is { } failure
            ? DigitalOceanResult<IReadOnlyList<DigitalOceanStartedAction>>.Fail(failure)
            : DigitalOceanResult<IReadOnlyList<DigitalOceanStartedAction>>.Accept(
                DigitalOceanWireMapper.ToRebuilds(reply.Value, since));
    }

    /// <inheritdoc/>
    public Task<DigitalOceanResult> DeleteSnapshotAsync(long snapshotId, CancellationToken ct)
    {
        var call = DigitalOceanCall.Delete(
            DigitalOceanOperations.DeleteSnapshot,
            DigitalOceanPaths.Snapshot(snapshotId),
            null);
        return _sender.SendEmptyAsync(call, ct);
    }

    /// <inheritdoc/>
    public Task<DigitalOceanActionState> GetActionStateAsync(long actionId, CancellationToken ct)
    {
        return _waiter.ReadStateAsync(actionId, ct);
    }

    /// <inheritdoc/>
    public Task<DigitalOceanResult<IReadOnlyList<DigitalOceanFirewall>>> FindFirewallsAsync(
        string name,
        CancellationToken ct)
    {
        return ReadAllAsync<DigitalOceanFirewallsWire, DigitalOceanFirewall>(
            DigitalOceanOperations.ListFirewalls,
            DigitalOceanPaths.Firewalls,
            [],
            (wire, page) => DigitalOceanFirewallMapper.ToPage(wire, page, name),
            ct);
    }

    /// <inheritdoc/>
    public async Task<DigitalOceanResult> CreateFirewallAsync(
        string name,
        long dropletId,
        DigitalOceanFirewallRuleSet rules,
        CancellationToken ct)
    {
        var call = DigitalOceanCall.Order(
            DigitalOceanOperations.CreateFirewall,
            DigitalOceanPaths.Firewalls,
            DigitalOceanFirewallMapper.ToBody(name, dropletId, rules));
        var reply = await _sender.SendAsync<DigitalOceanFirewallEnvelopeWire>(call, ct);
        return reply.Failure is { } failure ? DigitalOceanResult.Fail(failure) : DigitalOceanResult.Accept();
    }

    /// <inheritdoc/>
    public async Task<DigitalOceanResult> ReplaceFirewallAsync(
        string id,
        string name,
        long dropletId,
        DigitalOceanFirewallRuleSet rules,
        CancellationToken ct)
    {
        var call = DigitalOceanCall.Replace(
            DigitalOceanOperations.ReplaceFirewall,
            DigitalOceanPaths.Firewall(id),
            DigitalOceanFirewallMapper.ToBody(name, dropletId, rules));
        var reply = await _sender.SendAsync<DigitalOceanFirewallEnvelopeWire>(call, ct);
        return reply.Failure is { } failure ? DigitalOceanResult.Fail(failure) : DigitalOceanResult.Accept();
    }

    /// <inheritdoc/>
    public Task<DigitalOceanResult> DeleteFirewallAsync(string id, CancellationToken ct)
    {
        var call = DigitalOceanCall.Delete(
            DigitalOceanOperations.DeleteFirewall,
            DigitalOceanPaths.Firewall(id),
            null);
        return _sender.SendEmptyAsync(call, ct);
    }

    /// <summary>
    /// Builds one query argument.
    /// </summary>
    /// <param name="name">The argument name.</param>
    /// <param name="value">The argument value in clear text.</param>
    /// <returns>The pair.</returns>
    private static KeyValuePair<string, string> Pair(string name, string value)
    {
        return new KeyValuePair<string, string>(name, value);
    }

    /// <summary>
    /// Builds the arguments that ask for one page.
    /// </summary>
    /// <param name="page">The number of the page.</param>
    /// <param name="perPage">How many items one page holds.</param>
    /// <returns>The arguments.</returns>
    private static List<KeyValuePair<string, string>> PageQuery(int page, int perPage)
    {
        return
        [
            Pair(DigitalOceanQuery.Page, page.ToString(CultureInfo.InvariantCulture)),
            Pair(DigitalOceanQuery.PerPage, perPage.ToString(CultureInfo.InvariantCulture)),
        ];
    }

    /// <summary>
    /// Reads one metrics answer. A droplet without the monitoring agent, a token that may not read metrics and a
    /// platform that refuses the window all come back as an answer with no series, because a missing figure is
    /// not a failure of the usage read; an answer that leaves the outcome unknown is still thrown.
    /// </summary>
    /// <param name="operation">The label of the call.</param>
    /// <param name="path">The path of the metric.</param>
    /// <param name="window">The droplet and the window the figures are wanted for.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The answer, or one with no series.</returns>
    /// <exception cref="DigitalOceanApiException">
    /// The platform answered something that leaves the outcome unknown.
    /// </exception>
    private async Task<DigitalOceanMetricsWire> ReadMetricsAsync(
        string operation,
        string path,
        IReadOnlyList<KeyValuePair<string, string>> window,
        CancellationToken ct)
    {
        var reply = await _sender.SendAsync<DigitalOceanMetricsWire>(
            DigitalOceanCall.Probe(operation, path, window),
            ct);
        return reply.Failure is null ? reply.Value : new DigitalOceanMetricsWire(null);
    }

    /// <summary>
    /// Picks the one item a lookup is after out of a list answer.
    /// </summary>
    /// <typeparam name="T">The kind of item.</typeparam>
    /// <param name="list">The answer to the list call.</param>
    /// <param name="match">Tells whether an item is the one wanted.</param>
    /// <returns>The item, <c>NotFound</c> when the list holds none, or the list's own refusal.</returns>
    private static DigitalOceanResult<T> PickOne<T>(DigitalOceanResult<IReadOnlyList<T>> list, Func<T, bool> match)
        where T : class
    {
        if (list.Failure is { } failure)
        {
            return DigitalOceanResult<T>.Fail(failure);
        }

        var found = list.Value.FirstOrDefault(match);
        return found is null
            ? DigitalOceanResult<T>.Fail(DigitalOceanFailure.NotFound)
            : DigitalOceanResult<T>.Accept(found);
    }

    /// <summary>
    /// Reads every page of a list, for at most <see cref="DigitalOceanPaging.MaxPages"/> pages.
    /// </summary>
    /// <typeparam name="TWire">The shape of one page answer.</typeparam>
    /// <typeparam name="TItem">The kind of item the list holds.</typeparam>
    /// <param name="operation">The label of the call.</param>
    /// <param name="path">The path of the list.</param>
    /// <param name="filter">The arguments that narrow the list.</param>
    /// <param name="read">Maps a page answer and its page number to its items and the number of the next page.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Every item.</returns>
    /// <exception cref="DigitalOceanApiException">The list goes on for more than the page limit.</exception>
    private async Task<DigitalOceanResult<IReadOnlyList<TItem>>> ReadAllAsync<TWire, TItem>(
        string operation,
        string path,
        IReadOnlyList<KeyValuePair<string, string>> filter,
        Func<TWire, int, DigitalOceanPage<TItem>> read,
        CancellationToken ct)
        where TWire : class
        where TItem : class
    {
        var items = new List<TItem>();
        for (var page = DigitalOceanPaging.FirstPage; page <= DigitalOceanPaging.MaxPages; page++)
        {
            var paging = PageQuery(page, DigitalOceanPaging.PageSize);
            var call = DigitalOceanCall.Get(operation, path, [.. filter, .. paging]);
            var reply = await _sender.SendAsync<TWire>(call, ct);
            if (reply.Failure is { } failure)
            {
                return DigitalOceanResult<IReadOnlyList<TItem>>.Fail(failure);
            }

            var current = read(reply.Value, page);
            items.AddRange(current.Items);
            if (current.NextPage is null)
            {
                return DigitalOceanResult<IReadOnlyList<TItem>>.Accept(items);
            }
        }

        throw new DigitalOceanApiException(
            DigitalOceanApiFailureKind.InvalidAnswer,
            operation,
            "the list does not end");
    }

    /// <summary>
    /// Posts an action of a droplet and waits for it.
    /// </summary>
    /// <param name="operation">The label of the call.</param>
    /// <param name="id">The platform's id of the droplet.</param>
    /// <param name="body">The body that names the action.</param>
    /// <param name="limit">The longest the wait for the action may last.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or the refusal.</returns>
    /// <exception cref="DigitalOceanApiException">
    /// The answer holds no action, or the action did not succeed.
    /// </exception>
    private async Task<DigitalOceanResult> RunAsync(
        string operation,
        long id,
        object body,
        TimeSpan limit,
        CancellationToken ct)
    {
        var started = await StartAsync(operation, id, body, ct);
        if (started.Failure is { } failure)
        {
            return DigitalOceanResult.Fail(failure);
        }

        await _waiter.WaitAsync(started.Value.Id, started.Value.State, limit, ct);
        return DigitalOceanResult.Accept();
    }

    /// <summary>
    /// Posts an action of a droplet and returns the action without waiting for it.
    /// </summary>
    /// <param name="operation">The label of the call.</param>
    /// <param name="id">The platform's id of the droplet.</param>
    /// <param name="body">The body that names the action.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The action the platform accepted, or the refusal.</returns>
    /// <exception cref="DigitalOceanApiException">The answer holds no action.</exception>
    private async Task<DigitalOceanResult<DigitalOceanStartedAction>> StartAsync(
        string operation,
        long id,
        object body,
        CancellationToken ct)
    {
        var call = DigitalOceanCall.Post(operation, DigitalOceanPaths.DropletActions(id), body);
        var reply = await _sender.SendAsync<DigitalOceanActionEnvelopeWire>(call, ct);
        if (reply.Failure is { } failure)
        {
            return DigitalOceanResult<DigitalOceanStartedAction>.Fail(failure);
        }

        var action = reply.Value.Action;
        if (action is null || action.Id <= 0)
        {
            throw new DigitalOceanApiException(
                DigitalOceanApiFailureKind.InvalidAnswer,
                operation,
                "the answer holds no action");
        }

        return DigitalOceanResult<DigitalOceanStartedAction>.Accept(
            new DigitalOceanStartedAction(action.Id, DigitalOceanActionStates.Parse(action.Status)));
    }
}
