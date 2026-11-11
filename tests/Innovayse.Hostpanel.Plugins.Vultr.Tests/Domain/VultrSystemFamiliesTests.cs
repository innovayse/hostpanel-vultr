using Innovayse.Hostpanel.Plugins.Vultr.Domain;

namespace Innovayse.Hostpanel.Plugins.Vultr.Tests.Domain;

/// <summary>
/// Which entries of the system list can be installed by id alone.
/// </summary>
public sealed class VultrSystemFamiliesTests
{
    /// <summary>
    /// The families that need more than an id are not installable.
    /// </summary>
    /// <param name="family">The family word.</param>
    [Theory]
    [InlineData("iso")]
    [InlineData("snapshot")]
    [InlineData("backup")]
    [InlineData("application")]
    public void IsInstallable_FamilyThatNeedsMoreThanAnId_IsFalse(string family)
    {
        Assert.False(VultrSystemFamilies.IsInstallable(family));
    }

    /// <summary>
    /// An operating system family, a missing family and a word that only looks like an excluded one are
    /// installable, because the words are matched by exact name.
    /// </summary>
    /// <param name="family">The family word.</param>
    [Theory]
    [InlineData("ubuntu")]
    [InlineData(null)]
    [InlineData("ISO")]
    [InlineData("iso,debian")]
    [InlineData("1")]
    public void IsInstallable_OtherWord_IsTrue(string? family)
    {
        Assert.True(VultrSystemFamilies.IsInstallable(family));
    }
}
