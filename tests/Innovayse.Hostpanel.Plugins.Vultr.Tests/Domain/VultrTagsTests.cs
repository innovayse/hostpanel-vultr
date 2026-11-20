using Innovayse.Hostpanel.Plugins.Vultr.Domain;

namespace Innovayse.Hostpanel.Plugins.Vultr.Tests.Domain;

/// <summary>
/// The one tag the plugin keeps on an instance.
/// </summary>
public sealed class VultrTagsTests
{
    /// <summary>
    /// The tag of a service carries the id of the service.
    /// </summary>
    [Fact]
    public void ForService_BuildsThePrefixedTag()
    {
        Assert.Equal("hostpanel-service-42", VultrTags.ForService(42));
    }

    /// <summary>
    /// An instance belongs to the service whose exact tag it carries, and to no other.
    /// </summary>
    [Fact]
    public void IsOwnedBy_MatchesTheExactTagOnly()
    {
        string[] tags = ["web", "hostpanel-service-42"];

        Assert.True(VultrTags.IsOwnedBy(tags, 42));
        Assert.False(VultrTags.IsOwnedBy(tags, 4));
        Assert.False(VultrTags.IsOwnedBy(tags, 421));
        Assert.False(VultrTags.IsOwnedBy(["hostpanel-service-420"], 42));
        Assert.False(VultrTags.IsOwnedBy(["HOSTPANEL-SERVICE-42"], 42));
        Assert.False(VultrTags.IsOwnedBy([], 42));
    }
}
