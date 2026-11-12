using Innovayse.Hostpanel.Plugins.Vultr.Domain;

namespace Innovayse.Hostpanel.Plugins.Vultr.Tests.Domain;

/// <summary>
/// The provisioning reference of an instance and the id of a system.
/// </summary>
public sealed class VultrReferencesTests
{
    /// <summary>
    /// A UUID with hyphens is a reference, and it is written back in lower case.
    /// </summary>
    [Fact]
    public void TryParse_Uuid_ReadsItAndFormatsItInLowerCase()
    {
        var parsed = VultrReferences.TryParse("5B3A7F2E-11C4-4D0E-9A8B-6F1D2C3E4A5B", out var id);

        Assert.True(parsed);
        Assert.Equal("5b3a7f2e-11c4-4d0e-9a8b-6f1d2c3e4a5b", VultrReferences.Format(id));
    }

    /// <summary>
    /// Anything that is not a plain UUID with hyphens is not a reference the plugin issued.
    /// </summary>
    /// <param name="reference">The text.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("42")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    [InlineData("5b3a7f2e11c44d0e9a8b6f1d2c3e4a5b")]
    [InlineData("{5b3a7f2e-11c4-4d0e-9a8b-6f1d2c3e4a5b}")]
    [InlineData("5b3a7f2e-11c4-4d0e-9a8b-6f1d2c3e4a5b/../x")]
    [InlineData(" 5b3a7f2e-11c4-4d0e-9a8b-6f1d2c3e4a5b")]
    public void TryParse_AnythingElse_IsNotAReference(string? reference)
    {
        Assert.False(VultrReferences.TryParse(reference, out _));
    }

    /// <summary>
    /// The id of a system is a positive whole number of digits only.
    /// </summary>
    /// <param name="imageId">The text.</param>
    /// <param name="expected">Whether it is an id.</param>
    [Theory]
    [InlineData("215", true)]
    [InlineData("1", true)]
    [InlineData("0", false)]
    [InlineData("-5", false)]
    [InlineData("+5", false)]
    [InlineData("2 15", false)]
    [InlineData("215.0", false)]
    [InlineData("0x1F", false)]
    [InlineData("99999999999", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void SystemIds_TryParse_AcceptsOnlyPositiveDigits(string? imageId, bool expected)
    {
        Assert.Equal(expected, VultrSystemIds.TryParse(imageId, out _));
    }

    /// <summary>
    /// An id is kept as its decimal text, whatever the culture of the machine.
    /// </summary>
    [Fact]
    public void SystemIds_Format_WritesDecimalDigits()
    {
        Assert.Equal("215", VultrSystemIds.Format(215));
    }
}
