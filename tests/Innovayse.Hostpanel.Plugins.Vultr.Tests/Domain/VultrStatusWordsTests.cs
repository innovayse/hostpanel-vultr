using Innovayse.Hostpanel.Plugins.Vultr.Domain;
using Innovayse.Hostpanel.Plugins.Vultr.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Vultr.Tests.Domain;

/// <summary>
/// The reading of the status words of an instance: each word is matched by its exact name, so a number, a comma list or
/// a word in another case never passes for a status, as it would with an enum parser.
/// </summary>
public sealed class VultrStatusWordsTests
{
    /// <summary>
    /// Every status word the plugin knows reads as its status.
    /// </summary>
    [Fact]
    public void InstanceStatuses_Parse_KnownWords_ReadAsTheirStatus()
    {
        Assert.Equal(VultrInstanceStatus.Active, VultrInstanceStatuses.Parse("active"));
        Assert.Equal(VultrInstanceStatus.Pending, VultrInstanceStatuses.Parse("pending"));
        Assert.Equal(VultrInstanceStatus.Suspended, VultrInstanceStatuses.Parse("suspended"));
        Assert.Equal(VultrInstanceStatus.Resizing, VultrInstanceStatuses.Parse("resizing"));
    }

    /// <summary>
    /// Anything but an exact status word is unknown.
    /// </summary>
    /// <param name="word">The text.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Active")]
    [InlineData("1")]
    [InlineData("active,pending")]
    [InlineData(" active")]
    [InlineData("archived")]
    public void InstanceStatuses_Parse_AnythingElse_IsUnknown(string? word)
    {
        Assert.Equal(VultrInstanceStatus.Unknown, VultrInstanceStatuses.Parse(word));
    }

    /// <summary>
    /// Every power word the plugin knows reads as its status, and anything else is unknown.
    /// </summary>
    [Fact]
    public void PowerStatuses_Parse_ReadsExactWordsOnly()
    {
        Assert.Equal(VultrPowerStatus.Running, VultrPowerStatuses.Parse("running"));
        Assert.Equal(VultrPowerStatus.Stopped, VultrPowerStatuses.Parse("stopped"));
        Assert.Equal(VultrPowerStatus.Unknown, VultrPowerStatuses.Parse("Running"));
        Assert.Equal(VultrPowerStatus.Unknown, VultrPowerStatuses.Parse("1"));
        Assert.Equal(VultrPowerStatus.Unknown, VultrPowerStatuses.Parse("running,stopped"));
        Assert.Equal(VultrPowerStatus.Unknown, VultrPowerStatuses.Parse(null));
    }

    /// <summary>
    /// Every server word the plugin knows reads as its status, and anything else is unknown.
    /// </summary>
    [Fact]
    public void ServerStatuses_Parse_ReadsExactWordsOnly()
    {
        Assert.Equal(VultrServerStatus.None, VultrServerStatuses.Parse("none"));
        Assert.Equal(VultrServerStatus.Locked, VultrServerStatuses.Parse("locked"));
        Assert.Equal(VultrServerStatus.InstallingBooting, VultrServerStatuses.Parse("installingbooting"));
        Assert.Equal(VultrServerStatus.Ok, VultrServerStatuses.Parse("ok"));
        Assert.Equal(VultrServerStatus.Unknown, VultrServerStatuses.Parse("OK"));
        Assert.Equal(VultrServerStatus.Unknown, VultrServerStatuses.Parse("4"));
        Assert.Equal(VultrServerStatus.Unknown, VultrServerStatuses.Parse("ok,locked"));
        Assert.Equal(VultrServerStatus.Unknown, VultrServerStatuses.Parse(null));
    }
}
