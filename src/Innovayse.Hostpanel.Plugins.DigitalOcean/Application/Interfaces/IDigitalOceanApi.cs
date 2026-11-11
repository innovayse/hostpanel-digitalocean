using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Application.Interfaces;

/// <summary>
/// The calls the plugin makes to one DigitalOcean account. Every method returns the value, or a clear, final refusal
/// as a <see cref="DigitalOceanResult"/>; an answer that leaves the outcome unknown (a rate limit, a server error, an
/// answer that is too large or too slow, an action that fails or does not finish in time) is thrown as a
/// <see cref="Domain.Exceptions.DigitalOceanApiException"/>, as is an unreachable platform. A method that starts an
/// action returns only after the action ended.
/// </summary>
public interface IDigitalOceanApi
{
    /// <summary>
    /// Reads a droplet.
    /// </summary>
    /// <param name="id">The platform's id of the droplet.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The droplet, or <c>NotFound</c> when the account holds none under the id.</returns>
    Task<DigitalOceanResult<DigitalOceanDroplet>> GetDropletAsync(long id, CancellationToken ct);

    /// <summary>
    /// Finds the droplet a service created under a name. The platform keeps no name unique, so the droplet must carry
    /// the tag of the service as well.
    /// </summary>
    /// <param name="name">The droplet name.</param>
    /// <param name="serviceId">The host's id of the service that created the droplet.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The droplet, or <c>NotFound</c> when the service holds none under the name.</returns>
    Task<DigitalOceanResult<DigitalOceanDroplet>> FindDropletAsync(string name, int serviceId, CancellationToken ct);

    /// <summary>
    /// Reads one page of the droplets of the account.
    /// </summary>
    /// <param name="page">The number of the page, starting at 1.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The page.</returns>
    Task<DigitalOceanResult<DigitalOceanPage<DigitalOceanDroplet>>> ListDropletsAsync(int page, CancellationToken ct);

    /// <summary>
    /// Lists the plans (sizes) that can be ordered, every plan once.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The plans; the name of a plan is its slug.</returns>
    Task<DigitalOceanResult<IReadOnlyList<VirtualServerPlan>>> ListPlansAsync(CancellationToken ct);

    /// <summary>
    /// Finds a plan by its slug.
    /// </summary>
    /// <param name="slug">The size slug.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The plan, or <c>NotFound</c> when there is no such plan to order.</returns>
    Task<DigitalOceanResult<VirtualServerPlan>> FindPlanAsync(string slug, CancellationToken ct);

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
    /// Powers a droplet on and waits for it.
    /// </summary>
    /// <param name="id">The platform's id of the droplet.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or the refusal.</returns>
    Task<DigitalOceanResult> PowerOnAsync(long id, CancellationToken ct);

    /// <summary>
    /// Powers a droplet off (a hard power off) and waits for it.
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
    /// Puts a tag on a droplet, creating the tag first when the account does not know it yet.
    /// </summary>
    /// <param name="id">The platform's id of the droplet.</param>
    /// <param name="tag">The tag.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or the refusal.</returns>
    Task<DigitalOceanResult> AddTagAsync(long id, string tag, CancellationToken ct);

    /// <summary>
    /// Takes a tag off a droplet.
    /// </summary>
    /// <param name="id">The platform's id of the droplet.</param>
    /// <param name="tag">The tag.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or the refusal.</returns>
    Task<DigitalOceanResult> RemoveTagAsync(long id, string tag, CancellationToken ct);

    /// <summary>
    /// Moves a powered off droplet to another size, growing its disk, and waits for it.
    /// </summary>
    /// <param name="id">The platform's id of the droplet.</param>
    /// <param name="sizeSlug">The slug of the size.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or the refusal.</returns>
    Task<DigitalOceanResult> ResizeAsync(long id, string sizeSlug, CancellationToken ct);

    /// <summary>
    /// Reinstalls a droplet from an image, erasing its disk, and waits for it.
    /// </summary>
    /// <param name="id">The platform's id of the droplet.</param>
    /// <param name="imageSlug">The slug of the image.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or the refusal.</returns>
    Task<DigitalOceanResult> RebuildAsync(long id, string imageSlug, CancellationToken ct);

    /// <summary>
    /// Resets the root password of a droplet and waits for it. DigitalOcean mails the new password to the owner of the
    /// account and does not answer it.
    /// </summary>
    /// <param name="id">The platform's id of the droplet.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or the refusal.</returns>
    Task<DigitalOceanResult> ResetPasswordAsync(long id, CancellationToken ct);
}
