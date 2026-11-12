using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;

/// <summary>
/// Reads the status words of a DigitalOcean action.
/// </summary>
internal static class DigitalOceanActionStates
{
    /// <summary>
    /// The word for an action that is still running.
    /// </summary>
    public const string InProgress = "in-progress";

    /// <summary>
    /// The word for an action that finished.
    /// </summary>
    public const string Completed = "completed";

    /// <summary>
    /// The word for an action that failed.
    /// </summary>
    public const string Errored = "errored";

    /// <summary>
    /// Reads an action status word by its exact name.
    /// </summary>
    /// <param name="status">
    /// The <c>status</c> member of an action, or <see langword="null"/> when the answer had none.
    /// </param>
    /// <returns>
    /// The state; <see cref="DigitalOceanActionState.Unknown"/> for a word the plugin does not know.
    /// </returns>
    public static DigitalOceanActionState Parse(string? status)
    {
        return status switch
        {
            InProgress => DigitalOceanActionState.InProgress,
            Completed => DigitalOceanActionState.Completed,
            Errored => DigitalOceanActionState.Errored,
            _ => DigitalOceanActionState.Unknown,
        };
    }
}
