namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Enums;

/// <summary>
/// The final answers of DigitalOcean that the plugin turns into an outcome instead of an exception. Every other answer
/// (a rate limit, a server error, an unknown error id) leaves the result unknown and is thrown. The values start at 1.
/// </summary>
internal enum DigitalOceanFailure
{
    /// <summary>
    /// The platform has no such resource: it answered 404 with its <c>not_found</c> error id.
    /// </summary>
    NotFound = 1,

    /// <summary>
    /// The token is invalid or may not do this: HTTP 401 <c>unauthorized</c> or 403 <c>forbidden</c>.
    /// </summary>
    AccessDenied = 2,

    /// <summary>
    /// The platform refused an order for good: HTTP 422 <c>unprocessable_entity</c> on a call that places an order,
    /// such as a create. The id does not say which rule was broken, so the plugin never guesses one.
    /// </summary>
    Rejected = 3,
}
