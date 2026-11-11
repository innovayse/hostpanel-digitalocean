using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Tests.Domain;

/// <summary>
/// Reading the addresses of a droplet: an address is handed on only when it is one of the right family.
/// </summary>
public sealed class DigitalOceanAddressesTests
{
    /// <summary>
    /// A dotted IPv4 address is handed on as it is.
    /// </summary>
    [Fact]
    public void Ipv4_DottedAddress_IsKept()
    {
        Assert.Equal("192.0.2.17", DigitalOceanAddresses.Ipv4("192.0.2.17"));
    }

    /// <summary>
    /// Text that is not a dotted IPv4 address gives nothing: a short form, a network, an IPv6 address, a bad
    /// octet or none.
    /// </summary>
    /// <param name="text">The text.</param>
    [Theory]
    [InlineData("1")]
    [InlineData("192.0.2.17/24")]
    [InlineData("2001:db8::1")]
    [InlineData("999.0.2.1")]
    [InlineData("")]
    [InlineData(null)]
    public void Ipv4_NotADottedAddress_GivesNothing(string? text)
    {
        Assert.Null(DigitalOceanAddresses.Ipv4(text));
    }

    /// <summary>
    /// An IPv6 address is handed on in its shortest form.
    /// </summary>
    [Fact]
    public void Ipv6_Address_IsHandedOnInItsShortestForm()
    {
        Assert.Equal("2001:db8::1", DigitalOceanAddresses.Ipv6("2001:0DB8:0000:0000:0000:0000:0000:0001"));
    }

    /// <summary>
    /// Text that is not an IPv6 address gives nothing: an IPv4 address, a scoped address, a word, a blank or none.
    /// </summary>
    /// <param name="text">The text.</param>
    [Theory]
    [InlineData("192.0.2.17")]
    [InlineData("fe80::1%eth0")]
    [InlineData("not-an-address")]
    [InlineData("")]
    [InlineData(null)]
    public void Ipv6_NotAnIpv6Address_GivesNothing(string? text)
    {
        Assert.Null(DigitalOceanAddresses.Ipv6(text));
    }
}
