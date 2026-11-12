using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Enums;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Tests.Domain;

/// <summary>
/// The exception that says an outcome is unknown: its kind and HTTP status are data, its message is plain words.
/// </summary>
public sealed class DigitalOceanApiExceptionTests
{
    /// <summary>
    /// The kinds are numbered from 1, and a number never moves, because a value may be stored or compared by number.
    /// </summary>
    [Fact]
    public void Kinds_HaveExplicitValues()
    {
        Assert.Equal(1, (int)DigitalOceanApiFailureKind.RateLimited);
        Assert.Equal(2, (int)DigitalOceanApiFailureKind.ServerError);
        Assert.Equal(3, (int)DigitalOceanApiFailureKind.ActionTimedOut);
        Assert.Equal(4, (int)DigitalOceanApiFailureKind.TooLarge);
        Assert.Equal(5, (int)DigitalOceanApiFailureKind.InvalidAnswer);
        Assert.Equal(6, (int)DigitalOceanApiFailureKind.ActionFailed);
        Assert.Equal(7, (int)DigitalOceanApiFailureKind.Busy);
        Assert.Equal(8, (int)DigitalOceanApiFailureKind.Unreachable);
        Assert.Equal(9, (int)DigitalOceanApiFailureKind.TimedOut);
    }

    /// <summary>
    /// A problem that belongs to no call has a kind, no status and a message with the problem only.
    /// </summary>
    [Fact]
    public void Problem_HasAKindAndNoStatus()
    {
        var exception = new DigitalOceanApiException(DigitalOceanApiFailureKind.Busy, "the droplet is busy");

        Assert.Equal(DigitalOceanApiFailureKind.Busy, exception.Kind);
        Assert.Null(exception.HttpStatus);
        Assert.Equal("DigitalOcean: the droplet is busy.", exception.Message);
    }

    /// <summary>
    /// A problem of one call names the call, and still has no status.
    /// </summary>
    [Fact]
    public void ProblemOfACall_NamesTheCall()
    {
        var exception = new DigitalOceanApiException(
            DigitalOceanApiFailureKind.ActionTimedOut,
            "get action",
            "the wait did not end in time");

        Assert.Equal(DigitalOceanApiFailureKind.ActionTimedOut, exception.Kind);
        Assert.Null(exception.HttpStatus);
        Assert.Equal("DigitalOcean get action: the wait did not end in time.", exception.Message);
    }

    /// <summary>
    /// A problem with an answer carries the HTTP status as data and in the message.
    /// </summary>
    [Fact]
    public void ProblemWithAnAnswer_CarriesTheStatus()
    {
        var exception = new DigitalOceanApiException(
            DigitalOceanApiFailureKind.ServerError,
            "get droplet",
            503,
            "unexpected answer");

        Assert.Equal(DigitalOceanApiFailureKind.ServerError, exception.Kind);
        Assert.Equal(503, exception.HttpStatus);
        Assert.Equal("DigitalOcean get droplet failed with HTTP 503: unexpected answer.", exception.Message);
    }
}
