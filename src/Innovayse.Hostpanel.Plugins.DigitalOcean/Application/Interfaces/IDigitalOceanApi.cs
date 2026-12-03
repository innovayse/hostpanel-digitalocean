using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Application.Interfaces;

/// <summary>
/// The calls the plugin makes to one DigitalOcean account. Every method returns the value, or a clear, final refusal as
/// a <see cref="DigitalOceanResult"/>; an answer that leaves the outcome unknown (a rate limit, a server error, an
/// answer that is too large or too slow, an action that fails or does not finish in time) is thrown as a
/// <see cref="Domain.Exceptions.DigitalOceanApiException"/>, as is an unreachable platform. A method that starts an
/// action returns only after the action ended, except the calls that start a snapshot or a rebuild, which return the
/// action at once because they take minutes.
/// </summary>
internal interface IDigitalOceanApi
{
    /// <summary>
    /// Reads a droplet.
    /// </summary>
    /// <param name="id">The platform's id of the droplet.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The droplet, or <c>NotFound</c> when the account holds none under the id.</returns>
    Task<DigitalOceanResult<DigitalOceanDroplet>> GetDropletAsync(long id, CancellationToken ct);

    /// <summary>
    /// Lists the droplets that carry the tag of a service. The platform keeps no name unique, so the tag is how the
    /// droplets of one service are told from any other; the answer holds only droplets whose own tags name the service.
    /// </summary>
    /// <param name="serviceId">The host's id of the service that created the droplets.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The droplets of the service; empty when it holds none.</returns>
    Task<DigitalOceanResult<IReadOnlyList<DigitalOceanDroplet>>> ListServiceDropletsAsync(
        int serviceId,
        CancellationToken ct);

    /// <summary>
    /// Reads one page of the droplets of the account.
    /// </summary>
    /// <param name="page">The number of the page, starting at 1.</param>
    /// <param name="perPage">How many droplets one page holds.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The page.</returns>
    Task<DigitalOceanResult<DigitalOceanPage<DigitalOceanDroplet>>> ListDropletsAsync(
        int page,
        int perPage,
        CancellationToken ct);

    /// <summary>
    /// Lists the plans (sizes) that can be ordered, every plan once.
    /// </summary>
    /// <param name="region">
    /// The slug of the region the plans must be offered in, or <see langword="null"/> for every region.
    /// </param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The plans; the name of a plan is its slug.</returns>
    Task<DigitalOceanResult<IReadOnlyList<VirtualServerPlan>>> ListPlansAsync(string? region, CancellationToken ct);

    /// <summary>
    /// Lists the regions new droplets can be created in, every region once, each with the sizes
    /// <see cref="ListPlansAsync"/> lists for it.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The locations; the id of a location is the region slug.</returns>
    Task<DigitalOceanResult<IReadOnlyList<VirtualServerLocation>>> ListLocationsAsync(CancellationToken ct);

    /// <summary>
    /// Finds a plan by its slug.
    /// </summary>
    /// <param name="slug">The size slug.</param>
    /// <param name="region">
    /// The slug of the region the plan must be offered in, or <see langword="null"/> for every region.
    /// </param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The plan, or <c>NotFound</c> when there is no such plan to order.</returns>
    Task<DigitalOceanResult<VirtualServerPlan>> FindPlanAsync(string slug, string? region, CancellationToken ct);

    /// <summary>
    /// Lists the distribution images a droplet can be created or rebuilt from, every image once.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The images; the id of an image is its slug.</returns>
    Task<DigitalOceanResult<IReadOnlyList<VirtualServerImage>>> ListImagesAsync(CancellationToken ct);

    /// <summary>
    /// Finds an image by its slug.
    /// </summary>
    /// <param name="slug">The image slug.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The image, or <c>NotFound</c> when there is no such image to install.</returns>
    Task<DigitalOceanResult<VirtualServerImage>> FindImageAsync(string slug, CancellationToken ct);

    /// <summary>
    /// Creates a droplet and waits until the platform finished creating it.
    /// </summary>
    /// <param name="droplet">What to create.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The droplet as it is once created, with its addresses, or the refusal.</returns>
    Task<DigitalOceanResult<DigitalOceanDroplet>> CreateDropletAsync(
        DigitalOceanNewDroplet droplet,
        CancellationToken ct);

    /// <summary>
    /// Waits until the platform finished creating a droplet an earlier attempt started, so its addresses are known.
    /// </summary>
    /// <param name="id">The platform's id of the droplet.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The droplet once it is no longer being created, or the refusal.</returns>
    Task<DigitalOceanResult<DigitalOceanDroplet>> WaitUntilCreatedAsync(long id, CancellationToken ct);

    /// <summary>
    /// Powers a droplet on and waits for it.
    /// </summary>
    /// <param name="id">The platform's id of the droplet.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or the refusal.</returns>
    Task<DigitalOceanResult> PowerOnAsync(long id, CancellationToken ct);

    /// <summary>
    /// Powers a droplet off and waits for it: the system is asked to shut down first, and the power is cut only when
    /// the shutdown fails or does not end in time.
    /// </summary>
    /// <param name="id">The platform's id of the droplet.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or the refusal.</returns>
    Task<DigitalOceanResult> PowerOffAsync(long id, CancellationToken ct);

    /// <summary>
    /// Restarts a droplet (a soft reboot) and waits for it.
    /// </summary>
    /// <param name="id">The platform's id of the droplet.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or the refusal.</returns>
    Task<DigitalOceanResult> RebootAsync(long id, CancellationToken ct);

    /// <summary>
    /// Deletes a droplet. DigitalOcean bills a droplet until this succeeds.
    /// </summary>
    /// <param name="id">The platform's id of the droplet.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or the refusal; <c>NotFound</c> when the account holds no such droplet.</returns>
    Task<DigitalOceanResult> DeleteDropletAsync(long id, CancellationToken ct);

    /// <summary>
    /// Moves a powered off droplet to another size and waits for it.
    /// </summary>
    /// <param name="id">The platform's id of the droplet.</param>
    /// <param name="sizeSlug">The slug of the size.</param>
    /// <param name="growDisk">
    /// Whether the disk grows to the size of the new plan, which the platform cannot undo.
    /// </param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or the refusal.</returns>
    Task<DigitalOceanResult> ResizeAsync(long id, string sizeSlug, bool growDisk, CancellationToken ct);

    /// <summary>
    /// Reads what the monitoring agent of a droplet reported over the last few minutes. A droplet without the agent,
    /// or a token that may not read metrics, gives readings with no figures.
    /// </summary>
    /// <param name="id">The platform's id of the droplet.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The readings; a figure the platform did not report is <see langword="null"/>.</returns>
    Task<DigitalOceanResult<DigitalOceanReadings>> ReadReadingsAsync(long id, CancellationToken ct);

    /// <summary>
    /// Lists the snapshots of a droplet, every one once. The automatic backups of the droplet are not snapshots and
    /// are left out.
    /// </summary>
    /// <param name="id">The platform's id of the droplet.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The snapshots, or <c>NotFound</c> when the account holds no such droplet.</returns>
    Task<DigitalOceanResult<IReadOnlyList<DigitalOceanSnapshot>>> ListSnapshotsAsync(long id, CancellationToken ct);

    /// <summary>
    /// Starts a snapshot of a droplet and returns at once, without waiting for it: a snapshot takes minutes.
    /// </summary>
    /// <param name="id">The platform's id of the droplet.</param>
    /// <param name="name">The name of the snapshot.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The action that makes the snapshot, or the refusal.</returns>
    Task<DigitalOceanResult<DigitalOceanStartedAction>> StartSnapshotAsync(
        long id,
        string name,
        CancellationToken ct);

    /// <summary>
    /// Starts the replacement of the disk of a droplet by a snapshot and returns at once, without waiting for it.
    /// </summary>
    /// <param name="id">The platform's id of the droplet.</param>
    /// <param name="snapshotId">The platform's id of the snapshot.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The action that rebuilds the droplet, or the refusal.</returns>
    Task<DigitalOceanResult<DigitalOceanStartedAction>> StartRebuildAsync(
        long id,
        long snapshotId,
        CancellationToken ct);

    /// <summary>
    /// Lists the rebuilds among the recent actions of a droplet, which is how a rebuild whose answer was lost is found.
    /// The platform does not say which image a rebuild is for, so every rebuild of the droplet counts.
    /// </summary>
    /// <param name="id">The platform's id of the droplet.</param>
    /// <param name="since">The moment from which a rebuild counts.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The rebuilds that started at or after the moment, the newest first, or <c>NotFound</c> when the account holds
    /// no such droplet.
    /// </returns>
    Task<DigitalOceanResult<IReadOnlyList<DigitalOceanStartedAction>>> ListRebuildsAsync(
        long id,
        DateTimeOffset since,
        CancellationToken ct);

    /// <summary>
    /// Deletes a snapshot.
    /// </summary>
    /// <param name="snapshotId">The platform's id of the snapshot.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or the refusal; <c>NotFound</c> when the account holds no such snapshot.</returns>
    Task<DigitalOceanResult> DeleteSnapshotAsync(long snapshotId, CancellationToken ct);

    /// <summary>
    /// Reads the state of an action once.
    /// </summary>
    /// <param name="actionId">The platform's id of the action.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The state of the action, which may be errored or unknown: what that means is the caller's to decide. An action
    /// that cannot be read is thrown.
    /// </returns>
    Task<DigitalOceanActionState> GetActionStateAsync(long actionId, CancellationToken ct);

    /// <summary>
    /// Lists the cloud firewalls that bear a name, every one once. The account's other firewalls are never read.
    /// </summary>
    /// <param name="name">The name the firewalls must bear.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The firewalls with that name; empty when there is none.</returns>
    Task<DigitalOceanResult<IReadOnlyList<DigitalOceanFirewall>>> FindFirewallsAsync(string name, CancellationToken ct);

    /// <summary>
    /// Creates a cloud firewall that holds the rules and is applied to one droplet.
    /// </summary>
    /// <param name="name">The name of the firewall.</param>
    /// <param name="dropletId">The platform's id of the droplet.</param>
    /// <param name="rules">The rules, which hold at least one rule.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or the refusal.</returns>
    Task<DigitalOceanResult> CreateFirewallAsync(
        string name,
        long dropletId,
        DigitalOceanFirewallRuleSet rules,
        CancellationToken ct);

    /// <summary>
    /// Replaces the whole description of a cloud firewall: its rules and the one droplet it is applied to.
    /// </summary>
    /// <param name="id">The platform's id of the firewall.</param>
    /// <param name="name">The name of the firewall.</param>
    /// <param name="dropletId">The platform's id of the droplet.</param>
    /// <param name="rules">The rules, which hold at least one rule.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or the refusal; <c>NotFound</c> when the account holds no such firewall.</returns>
    Task<DigitalOceanResult> ReplaceFirewallAsync(
        string id,
        string name,
        long dropletId,
        DigitalOceanFirewallRuleSet rules,
        CancellationToken ct);

    /// <summary>
    /// Deletes a cloud firewall.
    /// </summary>
    /// <param name="id">The platform's id of the firewall.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or the refusal; <c>NotFound</c> when the account holds no such firewall.</returns>
    Task<DigitalOceanResult> DeleteFirewallAsync(string id, CancellationToken ct);
}
