using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Plugins.Vultr.Domain;
using Innovayse.Hostpanel.Plugins.Vultr.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Vultr.Tests.Domain;

/// <summary>
/// The keys of the plugin store that hold the marks of an instance.
/// </summary>
public sealed class VultrMarkKeysTests
{
    /// <summary>
    /// The id every sample instance has; synthetic.
    /// </summary>
    private static readonly Guid SampleId = new("5b3a7f2e-11c4-4d0e-9a8b-6f1d2c3e4a5b");

    /// <summary>
    /// A key names the instance and the mark, and the two marks of one instance have different keys.
    /// </summary>
    [Fact]
    public void For_NamesTheInstanceAndTheMark()
    {
        Assert.Equal(
            "instance:5b3a7f2e-11c4-4d0e-9a8b-6f1d2c3e4a5b:suspended",
            VultrMarkKeys.For(SampleId, VultrMark.Suspended));
        Assert.Equal(
            "instance:5b3a7f2e-11c4-4d0e-9a8b-6f1d2c3e4a5b:reinstalling",
            VultrMarkKeys.For(SampleId, VultrMark.Reinstalling));
        Assert.Equal(
            "instance:5b3a7f2e-11c4-4d0e-9a8b-6f1d2c3e4a5b:restoring",
            VultrMarkKeys.For(SampleId, VultrMark.Restoring));
        Assert.Equal(
            "instance:5b3a7f2e-11c4-4d0e-9a8b-6f1d2c3e4a5b:changing-plan",
            VultrMarkKeys.For(SampleId, VultrMark.ChangingPlan));
    }

    /// <summary>
    /// Every key is one the host's store accepts.
    /// </summary>
    [Fact]
    public void For_EveryMark_IsAValidStoreKey()
    {
        foreach (var mark in Enum.GetValues<VultrMark>())
        {
            Assert.True(PluginStoreKeys.IsValidKey(VultrMarkKeys.For(SampleId, mark)));
        }
    }

    /// <summary>
    /// A mark this code does not know is thrown, not turned into a key.
    /// </summary>
    [Fact]
    public void For_UnknownMark_Throws()
    {
        Assert.Throws<InvalidOperationException>(() => VultrMarkKeys.For(SampleId, (VultrMark)99));
    }
}
