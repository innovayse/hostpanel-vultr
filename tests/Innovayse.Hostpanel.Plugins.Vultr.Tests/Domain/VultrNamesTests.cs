using Innovayse.Hostpanel.Plugins.Vultr.Domain;

namespace Innovayse.Hostpanel.Plugins.Vultr.Tests.Domain;

/// <summary>
/// The rule for an instance name.
/// </summary>
public sealed class VultrNamesTests
{
    /// <summary>
    /// Lower case host names, with dots, digits and inner hyphens, are accepted.
    /// </summary>
    /// <param name="name">The name.</param>
    [Theory]
    [InlineData("web-0142")]
    [InlineData("a")]
    [InlineData("shop.example")]
    [InlineData("0-0")]
    public void IsValid_LowerCaseHostName_IsTrue(string name)
    {
        Assert.True(VultrNames.IsValid(name));
    }

    /// <summary>
    /// Anything that is not a lower case host name is refused before a request is sent.
    /// </summary>
    /// <param name="name">The name.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Web-0142")]
    [InlineData("-web")]
    [InlineData("web-")]
    [InlineData("web..one")]
    [InlineData("web_one")]
    [InlineData("web one")]
    [InlineData("web.")]
    public void IsValid_AnythingElse_IsFalse(string? name)
    {
        Assert.False(VultrNames.IsValid(name));
    }

    /// <summary>
    /// The length limits of a label and of a whole name hold at their edges.
    /// </summary>
    [Fact]
    public void IsValid_LengthLimits_HoldAtTheirEdges()
    {
        var longestLabel = new string('a', VultrNames.MaxLabelLength);
        var threeLabels = string.Join('.', longestLabel, longestLabel, longestLabel);
        var atTheLimit = threeLabels + "." + new string('a', VultrNames.MaxLength - threeLabels.Length - 1);

        Assert.True(VultrNames.IsValid(longestLabel));
        Assert.False(VultrNames.IsValid(longestLabel + "a"));
        Assert.Equal(VultrNames.MaxLength, atTheLimit.Length);
        Assert.True(VultrNames.IsValid(atTheLimit));
        Assert.False(VultrNames.IsValid(atTheLimit + "a"));
    }
}
