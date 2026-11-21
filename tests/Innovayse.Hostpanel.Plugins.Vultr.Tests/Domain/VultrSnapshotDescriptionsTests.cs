using Innovayse.Hostpanel.Plugins.Vultr.Domain;

namespace Innovayse.Hostpanel.Plugins.Vultr.Tests.Domain;

/// <summary>
/// The description that ties a snapshot to an instance and a name.
/// </summary>
public sealed class VultrSnapshotDescriptionsTests
{
    /// <summary>
    /// The id of an instance in these tests.
    /// </summary>
    private static readonly Guid Instance = new("00000000-0000-4000-8000-000000000001");

    /// <summary>
    /// A description names the instance and the name, and reads back as the name.
    /// </summary>
    [Fact]
    public void For_ThenTryRead_ReturnsTheName()
    {
        var description = VultrSnapshotDescriptions.For(Instance, "before the upgrade");

        Assert.Equal("hostpanel-00000000-0000-4000-8000-000000000001-before the upgrade", description);
        Assert.True(VultrSnapshotDescriptions.TryRead(description, Instance, out var name));
        Assert.Equal("before the upgrade", name);
    }

    /// <summary>
    /// A description written for another instance, or by hand, is not read.
    /// </summary>
    /// <param name="description">The description.</param>
    [Theory]
    [InlineData("hostpanel-00000000-0000-4000-8000-000000000002-nightly")]
    [InlineData("nightly")]
    [InlineData("hostpanel-00000000-0000-4000-8000-000000000001-")]
    [InlineData("hostpanel-00000000-0000-4000-8000-000000000001")]
    [InlineData("Hostpanel-00000000-0000-4000-8000-000000000001-nightly")]
    public void TryRead_DescriptionOfNothingTheInstanceOwns_IsFalse(string description)
    {
        Assert.False(VultrSnapshotDescriptions.TryRead(description, Instance, out var name));
        Assert.Equal(string.Empty, name);
    }

    /// <summary>
    /// A name is valid when it is printable ASCII, not blank and within the limit.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="valid">Whether it is valid.</param>
    [Theory]
    [InlineData("nightly", true)]
    [InlineData("a b~!", true)]
    [InlineData("", false)]
    [InlineData("  ", false)]
    [InlineData(" nightly", false)]
    [InlineData("nightly ", false)]
    [InlineData("night ly", true)]
    [InlineData("café", false)]
    [InlineData("tab\there", false)]
    [InlineData(null, false)]
    public void IsValidName_FollowsTheRule(string? name, bool valid)
    {
        Assert.Equal(valid, VultrSnapshotDescriptions.IsValidName(name));
    }

    /// <summary>
    /// The longest name is valid and one more character is not.
    /// </summary>
    [Fact]
    public void IsValidName_AtTheLimit_IsValidAndOneOverIsNot()
    {
        Assert.True(VultrSnapshotDescriptions.IsValidName(new string('a', VultrSnapshotDescriptions.MaxNameLength)));
        var tooLong = new string('a', VultrSnapshotDescriptions.MaxNameLength + 1);
        Assert.False(VultrSnapshotDescriptions.IsValidName(tooLong));
    }
}
