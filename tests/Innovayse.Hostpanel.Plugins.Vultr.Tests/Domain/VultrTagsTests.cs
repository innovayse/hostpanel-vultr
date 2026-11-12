using Innovayse.Hostpanel.Plugins.Vultr.Domain;

namespace Innovayse.Hostpanel.Plugins.Vultr.Tests.Domain;

/// <summary>
/// The tags the plugin keeps on an instance.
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

    /// <summary>
    /// An instance is suspended when it carries the exact suspended tag.
    /// </summary>
    [Fact]
    public void IsSuspended_MatchesTheExactTagOnly()
    {
        Assert.True(VultrTags.IsSuspended(["web", "hostpanel-suspended"]));
        Assert.False(VultrTags.IsSuspended(["hostpanel-suspended-soon"]));
        Assert.False(VultrTags.IsSuspended([]));
    }

    /// <summary>
    /// Marking an instance as suspended keeps every other tag and adds the mark once.
    /// </summary>
    [Fact]
    public void WithSuspended_True_KeepsOtherTagsAndAddsTheMarkOnce()
    {
        var tags = VultrTags.WithSuspended(["web", "hostpanel-service-42", "hostpanel-suspended"], true);

        Assert.Equal(new[] { "web", "hostpanel-service-42", "hostpanel-suspended" }, tags);
    }

    /// <summary>
    /// Lifting a suspension removes the mark and keeps every other tag.
    /// </summary>
    [Fact]
    public void WithSuspended_False_RemovesTheMarkOnly()
    {
        var tags = VultrTags.WithSuspended(["web", "hostpanel-suspended", "hostpanel-service-42"], false);

        Assert.Equal(new[] { "web", "hostpanel-service-42" }, tags);
    }
}
