using Innovayse.Hostpanel.Plugins.Vultr.Domain;

namespace Innovayse.Hostpanel.Plugins.Vultr.Tests.Domain;

/// <summary>
/// The reading of the addresses of an instance.
/// </summary>
public sealed class VultrAddressesTests
{
    /// <summary>
    /// A dotted IPv4 address is kept.
    /// </summary>
    [Fact]
    public void Ipv4From_DottedAddress_IsKept()
    {
        Assert.Equal("192.0.2.10", VultrAddresses.Ipv4From("192.0.2.10"));
    }

    /// <summary>
    /// The unassigned address, an empty text, a short form and an address of the other family are not addresses.
    /// </summary>
    /// <param name="text">The text.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("0.0.0.0")]
    [InlineData("1")]
    [InlineData("192.0.2")]
    [InlineData("192.0.2.300")]
    [InlineData("2001:db8::1")]
    [InlineData("not an address")]
    public void Ipv4From_NotARealAddress_IsNull(string? text)
    {
        Assert.Null(VultrAddresses.Ipv4From(text));
    }

    /// <summary>
    /// An IPv6 address is kept.
    /// </summary>
    [Fact]
    public void Ipv6From_Ipv6Address_IsKept()
    {
        Assert.Equal("2001:db8::10", VultrAddresses.Ipv6From("2001:db8::10"));
    }

    /// <summary>
    /// An empty text, the unspecified address and an address of the other family are not IPv6 addresses.
    /// </summary>
    /// <param name="text">The text.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("::")]
    [InlineData("192.0.2.10")]
    [InlineData("not:an:address")]
    public void Ipv6From_NotARealAddress_IsNull(string? text)
    {
        Assert.Null(VultrAddresses.Ipv6From(text));
    }
}
