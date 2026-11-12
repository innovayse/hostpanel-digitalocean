namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Enums;

/// <summary>
/// Why an operation ended with an exception instead of an outcome: every kind leaves the result unknown, so the host
/// retries. The values are explicit and start at 1; a value is never renumbered.
/// </summary>
public enum DigitalOceanApiFailureKind
{
    /// <summary>
    /// The platform answered HTTP 429: the account is calling too fast.
    /// </summary>
    RateLimited = 1,

    /// <summary>
    /// The platform answered with a status of 500 or above.
    /// </summary>
    ServerError = 2,

    /// <summary>
    /// A call or a wait did not end in time.
    /// </summary>
    Timeout = 3,

    /// <summary>
    /// An answer is larger than the plugin reads.
    /// </summary>
    TooLarge = 4,

    /// <summary>
    /// An answer is not what the platform documents: not its JSON, a member missing, a status or an address the plugin
    /// did not ask for.
    /// </summary>
    InvalidAnswer = 5,

    /// <summary>
    /// An action of the platform ended in an error or in a state the plugin does not know.
    /// </summary>
    ActionFailed = 6,

    /// <summary>
    /// The droplet is being created, is held by another change, is archived, or its status is unknown.
    /// </summary>
    Busy = 7,
}
