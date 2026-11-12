using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Enums;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;

/// <summary>
/// Decides what an error answer of DigitalOcean means. The decision uses the HTTP status and the platform's error
/// <c>id</c> only, never its message text: the message can echo what the caller sent (a droplet name, an image), and a
/// refusal read from such text could be forged by choosing the name. An answer that is not one of the clear, final
/// refusals below is not classified, and the caller throws, so the host retries. A rate limit (429) and a server error
/// (5xx) are never classified.
/// </summary>
internal static class DigitalOceanErrors
{
    /// <summary>
    /// The error id of an answer for a resource the platform does not hold.
    /// </summary>
    public const string NotFoundId = "not_found";

    /// <summary>
    /// The error id of an answer for a token the platform does not accept.
    /// </summary>
    public const string UnauthorizedId = "unauthorized";

    /// <summary>
    /// The error id of an answer for a token that may not do the call.
    /// </summary>
    public const string ForbiddenId = "forbidden";

    /// <summary>
    /// The error id of an answer for a request the platform understood but will not carry out.
    /// </summary>
    public const string UnprocessableId = "unprocessable_entity";

    /// <summary>
    /// The most characters of an error id the plugin repeats in an exception message.
    /// </summary>
    public const int MaxIdLength = 64;

    /// <summary>
    /// The HTTP status of an answer for a missing resource.
    /// </summary>
    private const int NotFoundStatus = (int)HttpStatusCode.NotFound;

    /// <summary>
    /// The HTTP status of an answer for a token the platform does not accept.
    /// </summary>
    private const int UnauthorizedStatus = (int)HttpStatusCode.Unauthorized;

    /// <summary>
    /// The HTTP status of an answer for a token that may not do the call.
    /// </summary>
    private const int ForbiddenStatus = (int)HttpStatusCode.Forbidden;

    /// <summary>
    /// The HTTP status of an answer for a request the platform will not carry out.
    /// </summary>
    private const int UnprocessableStatus = (int)HttpStatusCode.UnprocessableEntity;

    /// <summary>
    /// The HTTP status of an answer for an account that calls too fast.
    /// </summary>
    private const int RateLimitedStatus = (int)HttpStatusCode.TooManyRequests;

    /// <summary>
    /// The lowest HTTP status of an answer for a fault on the platform's side.
    /// </summary>
    private const int ServerErrorStatus = (int)HttpStatusCode.InternalServerError;

    /// <summary>
    /// Decides whether an error answer is one of the clear, final refusals.
    /// </summary>
    /// <param name="httpStatus">The HTTP status of the answer.</param>
    /// <param name="errorId">
    /// The <c>id</c> member of the answer, or <see langword="null"/> when the answer has none (for example an answer of
    /// a proxy).
    /// </param>
    /// <param name="invalidInputIsFinal">
    /// Whether HTTP 422 ends the call for good. It does for an order the plugin pre-checked, such as a create. For a
    /// change of an existing droplet the same answer also covers a droplet that is busy for a moment, so it is not
    /// treated as final.
    /// </param>
    /// <returns>
    /// The failure, or <see langword="null"/> when the answer is transient or unknown and the caller must throw.
    /// </returns>
    public static DigitalOceanFailure? Classify(int httpStatus, string? errorId, bool invalidInputIsFinal)
    {
        return (httpStatus, errorId) switch
        {
            (NotFoundStatus, NotFoundId) => DigitalOceanFailure.NotFound,
            (UnauthorizedStatus, UnauthorizedId) => DigitalOceanFailure.AccessDenied,
            (ForbiddenStatus, ForbiddenId) => DigitalOceanFailure.AccessDenied,
            (UnprocessableStatus, UnprocessableId) when invalidInputIsFinal => DigitalOceanFailure.Rejected,
            _ => null,
        };
    }

    /// <summary>
    /// Tells what an error answer that is not a clear, final refusal means.
    /// </summary>
    /// <param name="httpStatus">The HTTP status of the answer.</param>
    /// <returns>
    /// <see cref="DigitalOceanApiFailureKind.RateLimited"/> for 429,
    /// <see cref="DigitalOceanApiFailureKind.ServerError"/> for 500 and above, otherwise
    /// <see cref="DigitalOceanApiFailureKind.InvalidAnswer"/>.
    /// </returns>
    public static DigitalOceanApiFailureKind KindOf(int httpStatus)
    {
        return httpStatus switch
        {
            RateLimitedStatus => DigitalOceanApiFailureKind.RateLimited,
            >= ServerErrorStatus => DigitalOceanApiFailureKind.ServerError,
            _ => DigitalOceanApiFailureKind.InvalidAnswer,
        };
    }

    /// <summary>
    /// Turns a failure into the reason the host shows.
    /// </summary>
    /// <param name="failure">The failure.</param>
    /// <returns>The refusal reason.</returns>
    /// <exception cref="DigitalOceanApiException">
    /// <paramref name="failure"/> is <see cref="DigitalOceanFailure.NotFound"/>: a missing resource is an outcome of
    /// its own where it is expected, and anywhere else it is an answer the plugin cannot act on.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="failure"/> is not a defined failure.</exception>
    public static PanelRefusalReason ToRefusal(DigitalOceanFailure failure)
    {
        return failure switch
        {
            DigitalOceanFailure.AccessDenied => PanelRefusalReason.AccessDenied,
            DigitalOceanFailure.Rejected => PanelRefusalReason.Other,
            DigitalOceanFailure.NotFound => throw new DigitalOceanApiException(
                DigitalOceanApiFailureKind.InvalidAnswer,
                "the platform answered that a resource does not exist where the plugin expected it"),
            _ => throw new ArgumentOutOfRangeException(nameof(failure), failure, "The failure is not defined."),
        };
    }

    /// <summary>
    /// Turns a failure into the reason the host shows, giving a resource the platform does not hold the reason of the
    /// caller's choice.
    /// </summary>
    /// <param name="failure">The failure.</param>
    /// <param name="whenMissing">The reason for <see cref="DigitalOceanFailure.NotFound"/>.</param>
    /// <returns>The refusal reason.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="failure"/> is not a defined failure.</exception>
    public static PanelRefusalReason ToRefusal(DigitalOceanFailure failure, PanelRefusalReason whenMissing)
    {
        return failure == DigitalOceanFailure.NotFound ? whenMissing : ToRefusal(failure);
    }

    /// <summary>
    /// Returns an error id only when it is the short, lower case identifier DigitalOcean uses, so a message never
    /// repeats arbitrary text.
    /// </summary>
    /// <param name="errorId">The id as the answer carried it.</param>
    /// <returns>The id, or <see langword="null"/> when it is missing or not an identifier.</returns>
    public static string? SafeId(string? errorId)
    {
        if (string.IsNullOrEmpty(errorId) || errorId.Length > MaxIdLength)
        {
            return null;
        }

        return errorId.All(IsIdCharacter) ? errorId : null;
    }

    /// <summary>
    /// Tells whether a character may appear in an error id: a lower case letter, a digit or an underscore.
    /// </summary>
    /// <param name="character">The character.</param>
    /// <returns><see langword="true"/> when the character may appear.</returns>
    private static bool IsIdCharacter(char character)
    {
        return character is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '_';
    }
}
