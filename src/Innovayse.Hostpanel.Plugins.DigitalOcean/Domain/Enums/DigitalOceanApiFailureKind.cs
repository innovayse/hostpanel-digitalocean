namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Enums;

/// <summary>
/// Why an operation ended with an exception instead of an outcome: every kind leaves the result unknown, so the host
/// retries. The values are explicit and start at 1; a value is never renumbered. The enum is internal, like the
/// exception that carries it, because the host never refers to either.
/// </summary>
internal enum DigitalOceanApiFailureKind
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
    /// A wait for an action or for a droplet did not end in time.
    /// </summary>
    ActionTimedOut = 3,

    /// <summary>
    /// An answer is larger than the plugin reads.
    /// </summary>
    TooLarge = 4,

    /// <summary>
    /// An answer is not what the platform documents: not its JSON, a member missing, a status or an address the plugin
    /// did not ask for, an action in a state the plugin does not know, an action the platform will not show.
    /// </summary>
    InvalidAnswer = 5,

    /// <summary>
    /// An action of the platform ended in an error.
    /// </summary>
    ActionFailed = 6,

    /// <summary>
    /// The droplet is being created, is held by another change, is archived, or its status is unknown.
    /// </summary>
    Busy = 7,

    /// <summary>
    /// The platform could not be reached: the connection was refused or broke. The fault itself is not kept, because
    /// it names the host and the port.
    /// </summary>
    Unreachable = 8,

    /// <summary>
    /// One call did not finish within the deadline of a call.
    /// </summary>
    TimedOut = 9,
}
