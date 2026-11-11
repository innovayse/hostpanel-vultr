using Innovayse.Hostpanel.Plugins.Vultr.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Vultr.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Vultr.Tests.Infrastructure;

/// <summary>
/// Where the API is called and how the key is carried: only in a header, only over HTTPS, and never in a printed form.
/// </summary>
public sealed class VultrEndpointTests
{
    /// <summary>
    /// A server with a host name, SSL and a key gets the HTTPS address of the host on the default port.
    /// </summary>
    [Fact]
    public void TryCreate_ServerWithSslAndKey_UsesHttpsOnTheDefaultPort()
    {
        var endpoint = VultrEndpoint.TryCreate(ProviderHarness.Server());

        Assert.NotNull(endpoint);
        Assert.Equal(new Uri("https://api.vultr.example.test:443/"), endpoint.BaseAddress);
    }

    /// <summary>
    /// A port the host saved is used.
    /// </summary>
    [Fact]
    public void TryCreate_ServerWithPort_UsesThePort()
    {
        var server = ProviderHarness.Server() with { Port = 8443 };

        var endpoint = VultrEndpoint.TryCreate(server);

        Assert.NotNull(endpoint);
        Assert.Equal(8443, endpoint.BaseAddress.Port);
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
    /// A host name that is empty or not a host name, and a port outside the range, get no endpoint.
    /// </summary>
    /// <param name="host">The host name.</param>
    /// <param name="port">The port, or <see langword="null"/> for none.</param>
    [Theory]
    [InlineData("", null)]
    [InlineData("   ", null)]
    [InlineData("bad host name", null)]
    [InlineData("api.vultr.example.test", 0)]
    [InlineData("api.vultr.example.test", 65536)]
    [InlineData("api.vultr.example.test", -1)]
    public void TryCreate_UnusableHostOrPort_IsNull(string host, int? port)
    {
        var server = ProviderHarness.Server() with { Hostname = host, Port = port };

        Assert.Null(VultrEndpoint.TryCreate(server));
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
        Assert.Contains("api.vultr.example.test", text, StringComparison.Ordinal);
    }
}
