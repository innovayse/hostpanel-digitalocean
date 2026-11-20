using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Application.Interfaces;

/// <summary>
/// The calls the plugin makes to one DigitalOcean account. Every method returns the value, or a clear, final refusal as
/// a <see cref="DigitalOceanResult"/>; an answer that leaves the outcome unknown (a rate limit, a server error, an
/// answer that is too large or too slow, an action that fails or does not finish in time) is thrown as a
/// <see cref="Domain.Exceptions.DigitalOceanApiException"/>, as is an unreachable platform. A method that starts an
/// action returns only after the action ended.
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
}
