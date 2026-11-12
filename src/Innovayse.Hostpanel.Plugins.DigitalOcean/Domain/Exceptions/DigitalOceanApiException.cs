using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Exceptions;

/// <summary>
/// An answer or a state of DigitalOcean that leaves the outcome of an operation unknown: a rate limit, a server error,
/// an answer that is not the platform's JSON, an answer that is too large or too slow, a platform that could not be
/// reached, an action that failed or did not finish in time, or a droplet in the middle of another change. The host
/// treats the operation as unfinished and retries it. It never refers to this type: it only sees that the operation
/// threw, so the type is internal to the plugin. <see cref="Kind"/> says which of these it was and
/// <see cref="HttpStatus"/> carries the HTTP status when the platform answered one. The message names the operation,
/// the HTTP status and a short problem, and nothing else: no response body, no address, no token and no name.
/// </summary>
internal sealed class DigitalOceanApiException : Exception
{
    /// <summary>
    /// Initializes the exception for a problem that has no single call.
    /// </summary>
    /// <param name="kind">Why the outcome is unknown.</param>
    /// <param name="problem">What was wrong, in words that carry no platform text and no caller value.</param>
    public DigitalOceanApiException(DigitalOceanApiFailureKind kind, string problem)
        : base($"DigitalOcean: {problem}.")
    {
        Kind = kind;
    }

    /// <summary>
    /// Initializes the exception for a problem with one call that has no single HTTP status.
    /// </summary>
    /// <param name="kind">Why the outcome is unknown.</param>
    /// <param name="operation">The label of the call, for example <c>get action</c>.</param>
    /// <param name="problem">What was wrong, in words that carry no platform text and no caller value.</param>
    public DigitalOceanApiException(DigitalOceanApiFailureKind kind, string operation, string problem)
        : base($"DigitalOcean {operation}: {problem}.")
    {
        Kind = kind;
    }

    /// <summary>
    /// Initializes the exception for an answer of the platform.
    /// </summary>
    /// <param name="kind">Why the outcome is unknown.</param>
    /// <param name="operation">The label of the call, for example <c>get droplet</c>.</param>
    /// <param name="httpStatus">The HTTP status the platform answered.</param>
    /// <param name="problem">
    /// What was wrong with the answer, in words that carry no platform text and no caller value.
    /// </param>
    public DigitalOceanApiException(
        DigitalOceanApiFailureKind kind,
        string operation,
        int httpStatus,
        string problem)
        : base($"DigitalOcean {operation} failed with HTTP {httpStatus}: {problem}.")
    {
        Kind = kind;
        HttpStatus = httpStatus;
    }

    /// <summary>
    /// Gets why the outcome is unknown.
    /// </summary>
    public DigitalOceanApiFailureKind Kind { get; }

    /// <summary>
    /// Gets the HTTP status the platform answered, or <see langword="null"/> when the problem is not tied to an answer.
    /// </summary>
    public int? HttpStatus { get; }
}
