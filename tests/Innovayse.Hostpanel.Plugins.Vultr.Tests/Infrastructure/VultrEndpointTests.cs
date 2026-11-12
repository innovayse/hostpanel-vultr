using Innovayse.Hostpanel.Plugins.Vultr.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Vultr.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Vultr.Tests.Infrastructure;

/// <summary>
/// Where the API is called and how the key is carried: only to the API's own host and port, only in a header, only over
/// HTTPS, and never in a printed form.
/// </summary>
public sealed class VultrEndpointTests
{
    /// <summary>
    /// A server with the API's host name, SSL and a key gets the HTTPS address of the API on the standard port.
    /// </summary>
    [Fact]
    public void TryCreate_ServerWithSslAndKey_UsesHttpsOnTheStandardPort()
    {
        var endpoint = VultrEndpoint.TryCreate(ProviderHarness.Server());

        Assert.NotNull(endpoint);
        Assert.Equal(new Uri("https://api.vultr.com:443/"), endpoint.BaseAddress);
    }

    /// <summary>
    /// The standard port, written out, is the API's own and is accepted.
    /// </summary>
    [Fact]
    public void TryCreate_ServerWithTheStandardPort_IsAccepted()
    {
        var server = ProviderHarness.Server() with { Port = 443 };

        Assert.NotNull(VultrEndpoint.TryCreate(server));
    }

    /// <summary>
    /// The host name is compared without regard to case.
    /// </summary>
    [Fact]
    public void TryCreate_HostNameInOtherCase_IsAccepted()
    {
        var server = ProviderHarness.Server() with { Hostname = "API.Vultr.COM" };

        var endpoint = VultrEndpoint.TryCreate(server);

        Assert.NotNull(endpoint);
        Assert.Equal("api.vultr.com", endpoint.BaseAddress.Host);
    }

    /// <summary>
    /// A saved record that names any other host gets no endpoint, so the key can never be steered to a stranger.
    /// </summary>
    /// <param name="host">The host name.</param>
    [Theory]
    [InlineData("api.vultr.example.test")]
    [InlineData("vultr.com")]
    [InlineData("evil.example.test")]
    [InlineData("api.vultr.com.evil.example.test")]
    [InlineData("203.0.113.7")]
    [InlineData(" api.vultr.com")]
    [InlineData("api.vultr.com ")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("bad host name")]
    public void TryCreate_OtherHost_IsNull(string host)
    {
        var server = ProviderHarness.Server() with { Hostname = host };

        Assert.Null(VultrEndpoint.TryCreate(server));
    }

    /// <summary>
    /// A saved record that names any other port gets no endpoint, whether or not the port could be reached.
    /// </summary>
    /// <param name="port">The port.</param>
    [Theory]
    [InlineData(80)]
    [InlineData(8443)]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(65536)]
    public void TryCreate_OtherPort_IsNull(int port)
    {
        var server = ProviderHarness.Server() with { Port = port };

        Assert.Null(VultrEndpoint.TryCreate(server));
    }

    /// <summary>
    /// A server without SSL gets no endpoint, so the key can never travel in clear text.
    /// </summary>
    [Fact]
    public void TryCreate_ServerWithoutSsl_IsNull()
    {
        Assert.Null(VultrEndpoint.TryCreate(ProviderHarness.Server(useSsl: false)));
    }

    /// <summary>
    /// A key that is missing, blank, or holds a space or a control character gets no endpoint.
    /// </summary>
    /// <param name="key">The key.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("key with space")]
    [InlineData("key\nbreak")]
    [InlineData("key\tTab")]
    public void TryCreate_UnusableKey_IsNull(string? key)
    {
        Assert.Null(VultrEndpoint.TryCreate(ProviderHarness.Server(key)));
    }

    /// <summary>
    /// Only an HTTPS address of the API's own host and port is an address an answer may come from.
    /// </summary>
    /// <param name="address">The address.</param>
    /// <param name="expected">Whether the address is the API's.</param>
    [Theory]
    [InlineData("https://api.vultr.com/v2/instances", true)]
    [InlineData("https://API.VULTR.COM:443/v2/instances", true)]
    [InlineData("https://api.vultr.com:8443/v2/instances", false)]
    [InlineData("http://api.vultr.com/v2/instances", false)]
    [InlineData("https://other.example.test/v2/instances", false)]
    [InlineData("https://api.vultr.com.example.test/v2/instances", false)]
    public void IsApiAddress_DecidesByTheSchemeTheHostAndThePort(string address, bool expected)
    {
        Assert.Equal(expected, VultrEndpoint.IsApiAddress(new Uri(address)));
    }

    /// <summary>
    /// An address is the version segment, the path and the escaped query, and never holds the key.
    /// </summary>
    [Fact]
    public void Resolve_BuildsTheVersionedAddressWithAnEscapedQueryAndNoKey()
    {
        var endpoint = VultrEndpoint.TryCreate(ProviderHarness.Server())!;

        var address = endpoint.Resolve("instances", [new KeyValuePair<string, string>("label", "a b&c=d")]);

        Assert.Equal("/v2/instances", address.AbsolutePath);
        Assert.Equal("?label=a%20b%26c%3Dd", address.Query);
        Assert.DoesNotContain(FakeVultr.Key, address.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    /// The authorization header is the bearer scheme with the key.
    /// </summary>
    [Fact]
    public void Authorization_IsABearerHeaderWithTheKey()
    {
        var header = VultrEndpoint.TryCreate(ProviderHarness.Server())!.Authorization();

        Assert.Equal("Bearer", header.Scheme);
        Assert.Equal(FakeVultr.Key, header.Parameter);
    }

    /// <summary>
    /// The printed form shows the address and masks the key, so a log line or a failed assertion cannot leak it.
    /// </summary>
    [Fact]
    public void ToString_MasksTheKey()
    {
        var text = VultrEndpoint.TryCreate(ProviderHarness.Server())!.ToString();

        Assert.DoesNotContain(FakeVultr.Key, text, StringComparison.Ordinal);
        Assert.Contains("***", text, StringComparison.Ordinal);
        Assert.Contains("api.vultr.com", text, StringComparison.Ordinal);
    }
}
