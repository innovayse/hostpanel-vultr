using Innovayse.Hostpanel.Plugins.Vultr.Domain;

namespace Innovayse.Hostpanel.Plugins.Vultr.Tests.Domain;

/// <summary>
/// The rule for a region id.
/// </summary>
public sealed class VultrRegionsTests
{
    /// <summary>
    /// Short lower case ids of letters and digits are accepted.
    /// </summary>
    /// <param name="region">The id.</param>
    [Theory]
    [InlineData("ewr")]
    [InlineData("fra")]
    [InlineData("ap2")]
    [InlineData("ab")]
    public void IsValid_ShortLowerCaseId_IsTrue(string region)
    {
        Assert.True(VultrRegions.IsValid(region));
    }

    /// <summary>
    /// Anything else is refused, so a setting can never put a path or a query into an address.
    /// </summary>
    /// <param name="region">The id.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("e")]
    [InlineData("EWR")]
    [InlineData("ew r")]
    [InlineData("ewr,fra")]
    [InlineData("ewr/../x")]
    [InlineData("new-york")]
    [InlineData("abcdefghijklmnopq")]
    public void IsValid_AnythingElse_IsFalse(string? region)
    {
        Assert.False(VultrRegions.IsValid(region));
    }
}
