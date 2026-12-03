using System.Globalization;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Results;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Enums;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Application;

/// <summary>
/// The reads: usage, the plan and image lists, the droplet listing and the connection test; none changes a droplet.
/// </summary>
internal sealed class DigitalOceanReadOperations
{
    /// <summary>
    /// The clock the usage figures are stamped with.
    /// </summary>
    private readonly TimeProvider _time;

    /// <summary>
    /// Where the suspension of a service is kept.
    /// </summary>
    private readonly IDigitalOceanServiceState _state;

    /// <summary>
    /// Initializes the operations.
    /// </summary>
    /// <param name="time">The clock the usage figures are stamped with.</param>
    /// <param name="state">Where the suspension of a service is kept.</param>
    public DigitalOceanReadOperations(TimeProvider time, IDigitalOceanServiceState state)
    {
        _time = time;
        _state = state;
    }

    /// <summary>
    /// Reads the figures of a droplet: the power state, the memory, disk and traffic the size gives, and, for a droplet
    /// that runs, the processor load and the memory in use that its monitoring agent reported over the last minutes.
    /// DigitalOcean reports no disk in use and no traffic used, so those figures are absent. A droplet without the
    /// agent has no processor or memory figures in use; that is not a refusal.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="service">The service and its droplet.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The figures, or <c>NotFound</c>.</returns>
    /// <exception cref="DigitalOceanApiException">
    /// The platform answered something that leaves the outcome unknown.
    /// </exception>
    public async Task<ValueResult<VirtualServerUsage, PanelRefusalReason>> UsageAsync(
        IDigitalOceanApi api,
        PanelService service,
        CancellationToken ct)
    {
        var loaded = await DigitalOceanDropletAccess.LoadAsync(api, service, ct);
        if (loaded.Failure is { } missing)
        {
            return DigitalOceanDropletAccess.ValueFor<VirtualServerUsage>(missing);
        }

        var droplet = loaded.Value;
        var suspended = await _state.IsSuspendedAsync(service.ServiceId, ct);
        var readings = new DigitalOceanReadings(null, null, null);
        if (!suspended && droplet.Status == DigitalOceanDropletStatus.Active)
        {
            var read = await api.ReadReadingsAsync(droplet.Id, ct);
            readings = read.Failure is null ? read.Value : readings;
        }

        return ValueResult<VirtualServerUsage, PanelRefusalReason>.Done(
            new VirtualServerUsage(
                suspended ? VirtualServerPowerState.Suspended : droplet.PowerState,
                readings.CpuPercent,
                readings.MemoryUsedBytes,
                readings.MemoryTotalBytes ?? droplet.MemoryBytes,
                null,
                droplet.DiskBytes,
                null,
                droplet.TransferBytes,
                _time.GetUtcNow()));
    }

    /// <summary>
    /// Lists the distribution images.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Every image once, or a refusal.</returns>
    /// <exception cref="DigitalOceanApiException">
    /// The platform answered something that leaves the outcome unknown.
    /// </exception>
    public async Task<ValueResult<IReadOnlyList<VirtualServerImage>, PanelRefusalReason>> ListImagesAsync(
        IDigitalOceanApi api,
        CancellationToken ct)
    {
        var images = await api.ListImagesAsync(ct);
        return images.Failure is { } failure
            ? ValueResult<IReadOnlyList<VirtualServerImage>, PanelRefusalReason>.Refused(
                DigitalOceanErrors.ToRefusal(failure))
            : ValueResult<IReadOnlyList<VirtualServerImage>, PanelRefusalReason>.Done(images.Value);
    }

    /// <summary>
    /// Lists the plans.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="region">
    /// The slug of the region the plans must be offered in, or <see langword="null"/> for every region.
    /// </param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Every plan once, or a refusal.</returns>
    /// <exception cref="DigitalOceanApiException">
    /// The platform answered something that leaves the outcome unknown.
    /// </exception>
    public async Task<ValueResult<IReadOnlyList<VirtualServerPlan>, PanelRefusalReason>> ListPlansAsync(
        IDigitalOceanApi api,
        string? region,
        CancellationToken ct)
    {
        var plans = await api.ListPlansAsync(region, ct);
        return plans.Failure is { } failure
            ? ValueResult<IReadOnlyList<VirtualServerPlan>, PanelRefusalReason>.Refused(
                DigitalOceanErrors.ToRefusal(failure))
            : ValueResult<IReadOnlyList<VirtualServerPlan>, PanelRefusalReason>.Done(plans.Value);
    }

    /// <summary>
    /// Lists the regions new droplets can be created in, each with the sizes it offers.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Every location once, or a refusal.</returns>
    public async Task<ValueResult<IReadOnlyList<VirtualServerLocation>, PanelRefusalReason>> ListLocationsAsync(
        IDigitalOceanApi api,
        CancellationToken ct)
    {
        var locations = await api.ListLocationsAsync(ct);
        return locations.Failure is { } failure
            ? ValueResult<IReadOnlyList<VirtualServerLocation>, PanelRefusalReason>.Refused(
                DigitalOceanErrors.ToRefusal(failure))
            : ValueResult<IReadOnlyList<VirtualServerLocation>, PanelRefusalReason>.Done(locations.Value);
    }

    /// <summary>
    /// Lists one page of the droplets of the account. DigitalOcean documents no sort order for the list, so a droplet
    /// created or deleted while a listing runs can be seen twice or missed; a listing that follows the cursors to the
    /// end of an account that does not change returns every droplet exactly once. The cursor is the next page number.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="cursor">The cursor of the previous page, or <see langword="null"/> for the first page.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The page, or a refusal.</returns>
    /// <exception cref="ArgumentException"><paramref name="cursor"/> is not one this plugin issued.</exception>
    /// <exception cref="DigitalOceanApiException">
    /// The platform answered something that leaves the outcome unknown.
    /// </exception>
    public async Task<PanelAccountListResult> ListServersAsync(
        IDigitalOceanApi api,
        string? cursor,
        CancellationToken ct)
    {
        var page = DigitalOceanPaging.FirstPage;
        if (cursor is not null
            && (!int.TryParse(cursor, NumberStyles.None, CultureInfo.InvariantCulture, out page)
                || page < DigitalOceanPaging.FirstPage))
        {
            throw new ArgumentException("The cursor is not one this plugin issued.", nameof(cursor));
        }

        var listed = await api.ListDropletsAsync(page, DigitalOceanPaging.PageSize, ct);
        if (listed.Failure is { } failure)
        {
            return PanelAccountListResult.Refused(DigitalOceanErrors.ToRefusal(failure));
        }

        var accounts = new List<PanelAccount>();
        foreach (var droplet in listed.Value.Items)
        {
            accounts.Add(new PanelAccount(
                droplet.Reference,
                droplet.Name,
                await IsSuspendedAsync(droplet, ct) ? PanelAccountStatus.Suspended : PanelAccountStatus.Active,
                droplet.SizeSlug,
                null));
        }

        return PanelAccountListResult.Page(accounts, listed.Value.NextPage?.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// Checks that the token is accepted by reading a page of one droplet, which still reports the total. It never
    /// throws for a platform that cannot be reached: that is the answer it exists to give. DigitalOcean reports no
    /// version, so none is returned.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>Connected</c> with the number of droplets, <c>AuthenticationFailed</c> when the token is refused,
    /// <c>Unreachable</c> otherwise.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">The platform's failure is not a defined failure.</exception>
    public async Task<PanelConnectionTestResult> TestConnectionAsync(IDigitalOceanApi api, CancellationToken ct)
    {
        try
        {
            var listed = await api.ListDropletsAsync(DigitalOceanPaging.FirstPage, DigitalOceanPaging.ProbeSize, ct);
            return listed.Failure switch
            {
                null => PanelConnectionTestResult.Connected(null, listed.Value.Total),
                DigitalOceanFailure.AccessDenied => PanelConnectionTestResult.Failed(
                    PanelConnectionOutcome.AuthenticationFailed),
                DigitalOceanFailure.NotFound or DigitalOceanFailure.Rejected => PanelConnectionTestResult.Failed(
                    PanelConnectionOutcome.Unreachable),
                _ => throw new ArgumentOutOfRangeException(nameof(listed), listed.Failure, "Not a defined failure."),
            };
        }
        catch (Exception exception) when (IsUnreachable(exception) && !ct.IsCancellationRequested)
        {
            return PanelConnectionTestResult.Failed(PanelConnectionOutcome.Unreachable);
        }
    }

    /// <summary>
    /// Tells whether the host suspended the service a droplet was created for. A droplet no service of this plugin
    /// created (it carries no service tag) is never suspended.
    /// </summary>
    /// <param name="droplet">The droplet.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="true"/> when the service of the droplet is suspended.</returns>
    private async Task<bool> IsSuspendedAsync(DigitalOceanDroplet droplet, CancellationToken ct)
    {
        return DigitalOceanTags.ServiceIdOf(droplet.Tags) is { } serviceId
            && await _state.IsSuspendedAsync(serviceId, ct);
    }

    /// <summary>
    /// Tells whether an exception means the platform could not be reached or did not answer usefully.
    /// </summary>
    /// <param name="exception">The exception.</param>
    /// <returns>
    /// <see langword="true"/> for a failure the plugin threw, a platform that could not be reached included, or a
    /// timeout.
    /// </returns>
    private static bool IsUnreachable(Exception exception)
    {
        return exception is DigitalOceanApiException or OperationCanceledException;
    }
}
