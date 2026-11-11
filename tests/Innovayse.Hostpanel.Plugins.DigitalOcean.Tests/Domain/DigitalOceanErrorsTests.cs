using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Enums;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Tests.Domain;

/// <summary>
/// What an error answer means: the status and the error id decide, nothing else, and everything unclear is
/// not classified.
/// </summary>
public sealed class DigitalOceanErrorsTests
{
    /// <summary>
    /// The pairs of status and error id that are clear, final refusals are classified.
    /// </summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="id">The error id.</param>
    /// <param name="expected">The failure.</param>
    [Theory]
    [InlineData(HttpStatusCode.NotFound, "not_found", DigitalOceanFailure.NotFound)]
    [InlineData(HttpStatusCode.Unauthorized, "unauthorized", DigitalOceanFailure.AccessDenied)]
    [InlineData(HttpStatusCode.Forbidden, "forbidden", DigitalOceanFailure.AccessDenied)]
    public void Classify_ClearRefusal_GivesTheFailure(HttpStatusCode status, string id, DigitalOceanFailure expected)
    {
        Assert.Equal(expected, DigitalOceanErrors.Classify((int)status, id, false));
    }

    /// <summary>
    /// A status without its own id is not classified: a 404 from a proxy must never read as a missing droplet.
    /// </summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="id">The error id, or <see langword="null"/>.</param>
    [Theory]
    [InlineData(HttpStatusCode.NotFound, null)]
    [InlineData(HttpStatusCode.NotFound, "droplet_not_found")]
    [InlineData(HttpStatusCode.NotFound, "forbidden")]
    [InlineData(HttpStatusCode.Forbidden, "not_found")]
    [InlineData(HttpStatusCode.BadRequest, "not_found")]
    public void Classify_StatusAndIdDisagree_IsNotClassified(HttpStatusCode status, string? id)
    {
        Assert.Null(DigitalOceanErrors.Classify((int)status, id, true));
    }

    /// <summary>
    /// A rate limit and a server error are never classified, whatever id they carry, so the caller throws.
    /// </summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="id">The error id.</param>
    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests, "too_many_requests")]
    [InlineData(HttpStatusCode.InternalServerError, "server_error")]
    [InlineData(HttpStatusCode.BadGateway, "not_found")]
    [InlineData(HttpStatusCode.ServiceUnavailable, "service_unavailable")]
    public void Classify_RateLimitOrServerError_IsNotClassified(HttpStatusCode status, string id)
    {
        Assert.Null(DigitalOceanErrors.Classify((int)status, id, true));
    }

    /// <summary>
    /// HTTP 422 is a final refusal only for a call that places an order.
    /// </summary>
    [Fact]
    public void Classify_Unprocessable_IsFinalOnlyForAnOrder()
    {
        var status = (int)HttpStatusCode.UnprocessableEntity;
        Assert.Equal(DigitalOceanFailure.Rejected, DigitalOceanErrors.Classify(status, "unprocessable_entity", true));
        Assert.Null(DigitalOceanErrors.Classify(status, "unprocessable_entity", false));
        Assert.Null(DigitalOceanErrors.Classify(status, "invalid_input", true));
    }

    /// <summary>
    /// A refusal is turned into the reason the host shows, and a missing resource has none.
    /// </summary>
    [Fact]
    public void ToRefusal_Failures_GiveTheReasonOrThrow()
    {
        Assert.Equal(PanelRefusalReason.AccessDenied, DigitalOceanErrors.ToRefusal(DigitalOceanFailure.AccessDenied));
        Assert.Equal(PanelRefusalReason.Other, DigitalOceanErrors.ToRefusal(DigitalOceanFailure.Rejected));
        Assert.Throws<DigitalOceanApiException>(() => DigitalOceanErrors.ToRefusal(DigitalOceanFailure.NotFound));
    }

    /// <summary>
    /// An error id is repeated only when it is a short lower case identifier.
    /// </summary>
    /// <param name="id">The error id.</param>
    /// <param name="expected">What is repeated, or <see langword="null"/> for nothing.</param>
    [Theory]
    [InlineData("too_many_requests", "too_many_requests")]
    [InlineData("error_42", "error_42")]
    [InlineData("Droplet web-0142 is slow", null)]
    [InlineData("UPPER", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void SafeId_Identifier_IsKeptAndAnythingElseIsDropped(string? id, string? expected)
    {
        Assert.Equal(expected, DigitalOceanErrors.SafeId(id));
    }

    /// <summary>
    /// An identifier longer than the limit is dropped.
    /// </summary>
    [Fact]
    public void SafeId_TooLong_IsDropped()
    {
        Assert.Null(DigitalOceanErrors.SafeId(new string('a', DigitalOceanErrors.MaxIdLength + 1)));
        Assert.NotNull(DigitalOceanErrors.SafeId(new string('a', DigitalOceanErrors.MaxIdLength)));
    }
}
