using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Tests.Domain;

/// <summary>
/// The two result types: a value or a clear refusal, never both.
/// </summary>
public sealed class DigitalOceanResultTests
{
    /// <summary>
    /// An accepted result without a value has no failure.
    /// </summary>
    [Fact]
    public void Accept_HasNoFailure()
    {
        Assert.Null(DigitalOceanResult.Accept().Failure);
    }

    /// <summary>
    /// A failed result without a value carries its failure.
    /// </summary>
    [Fact]
    public void Fail_CarriesTheFailure()
    {
        var result = DigitalOceanResult.Fail(DigitalOceanFailure.AccessDenied);

        Assert.Equal(DigitalOceanFailure.AccessDenied, result.Failure);
    }

    /// <summary>
    /// An accepted result with a value gives it back and has no failure.
    /// </summary>
    [Fact]
    public void AcceptWithValue_GivesTheValue()
    {
        var result = DigitalOceanResult<string>.Accept("value");
        Assert.Null(result.Failure);
        Assert.Equal("value", result.Value);
    }

    /// <summary>
    /// A refused result with a value type has a failure and no value to read.
    /// </summary>
    [Fact]
    public void FailWithValue_HasNoValue()
    {
        var result = DigitalOceanResult<string>.Fail(DigitalOceanFailure.NotFound);
        Assert.Equal(DigitalOceanFailure.NotFound, result.Failure);
        Assert.Throws<InvalidOperationException>(() => result.Value);
    }
}
