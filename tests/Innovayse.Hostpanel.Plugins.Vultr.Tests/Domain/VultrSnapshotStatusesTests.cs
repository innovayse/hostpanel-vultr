using Innovayse.Hostpanel.Plugins.Vultr.Domain;
using Innovayse.Hostpanel.Plugins.Vultr.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Vultr.Tests.Domain;

/// <summary>
/// The status words of a snapshot are read by their exact names.
/// </summary>
public sealed class VultrSnapshotStatusesTests
{
    /// <summary>
    /// The two words the plugin knows are read.
    /// </summary>
    [Fact]
    public void Parse_KnownWords_AreRead()
    {
        Assert.Equal(VultrSnapshotStatus.Pending, VultrSnapshotStatuses.Parse("pending"));
        Assert.Equal(VultrSnapshotStatus.Complete, VultrSnapshotStatuses.Parse("complete"));
    }

    /// <summary>
    /// Anything else, in another case, empty or missing, is unknown and is never taken for a finished snapshot.
    /// </summary>
    /// <param name="word">The word.</param>
    [Theory]
    [InlineData("Complete")]
    [InlineData("COMPLETE")]
    [InlineData("complete,pending")]
    [InlineData("1")]
    [InlineData("")]
    [InlineData(null)]
    public void Parse_AnythingElse_IsUnknown(string? word)
    {
        Assert.Equal(VultrSnapshotStatus.Unknown, VultrSnapshotStatuses.Parse(word));
    }
}
