using Innovayse.Hostpanel.Plugins.Vultr.Domain;

namespace Innovayse.Hostpanel.Plugins.Vultr.Tests.Domain;

/// <summary>
/// The product options of a create: the defaults, the exact words and the refusal of anything else.
/// </summary>
public sealed class VultrProductOptionsTests
{
    /// <summary>
    /// No options, or none of the plugin's, give the defaults: no paid backups and an IPv6 address.
    /// </summary>
    [Fact]
    public void Read_NoOptions_GivesTheDefaults()
    {
        Assert.Equal(VultrCreateOptions.Default, VultrProductOptions.Read(null));
        Assert.Equal(VultrCreateOptions.Default, VultrProductOptions.Read(new Dictionary<string, string>()));
        Assert.Equal(
            VultrCreateOptions.Default,
            VultrProductOptions.Read(new Dictionary<string, string> { ["other"] = "x" }));
    }

    /// <summary>
    /// Each option is read by its exact word.
    /// </summary>
    /// <param name="backups">The backups word.</param>
    /// <param name="ipv6">The IPv6 word.</param>
    /// <param name="expectedBackups">Whether backups are on.</param>
    /// <param name="expectedIpv6">Whether IPv6 is on.</param>
    [Theory]
    [InlineData("enabled", "true", true, true)]
    [InlineData("disabled", "false", false, false)]
    [InlineData("enabled", "false", true, false)]
    public void Read_KnownWords_AreRead(string backups, string ipv6, bool expectedBackups, bool expectedIpv6)
    {
        var options = new Dictionary<string, string> { ["backups"] = backups, ["enableIpv6"] = ipv6 };

        Assert.Equal(new VultrCreateOptions(expectedBackups, expectedIpv6), VultrProductOptions.Read(options));
    }

    /// <summary>
    /// A word that is not exactly one of the plugin's, in another case or another spelling, is refused.
    /// </summary>
    /// <param name="key">The option.</param>
    /// <param name="value">The value.</param>
    [Theory]
    [InlineData("backups", "ENABLED")]
    [InlineData("backups", "true")]
    [InlineData("backups", " enabled")]
    [InlineData("enableIpv6", "True")]
    [InlineData("enableIpv6", "enabled")]
    public void Read_UnknownWord_IsNull(string key, string value)
    {
        Assert.Null(VultrProductOptions.Read(new Dictionary<string, string> { [key] = value }));
    }

    /// <summary>
    /// A key is matched by its exact name, so another case is an option the plugin does not know.
    /// </summary>
    [Fact]
    public void Read_KeyInAnotherCase_IsIgnored()
    {
        var options = new Dictionary<string, string> { ["Backups"] = "enabled" };

        Assert.Equal(VultrCreateOptions.Default, VultrProductOptions.Read(options));
    }
}
