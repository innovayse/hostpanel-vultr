using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Plugins.Vultr.Domain;
using Innovayse.Hostpanel.Plugins.Vultr.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Vultr.Infrastructure.Storage;

namespace Innovayse.Hostpanel.Plugins.Vultr.Tests.Infrastructure;

/// <summary>
/// The marks of the instances in the host's plugin store.
/// </summary>
public sealed class VultrMarkStoreTests
{
    /// <summary>
    /// The first sample instance; synthetic.
    /// </summary>
    private static readonly Guid First = new("5b3a7f2e-11c4-4d0e-9a8b-6f1d2c3e4a5b");

    /// <summary>
    /// The second sample instance; synthetic.
    /// </summary>
    private static readonly Guid Second = new("6c4b8a3f-22d5-4e1f-8b9c-7a2e3d4f5b6c");

    /// <summary>
    /// Gets the store the marks are kept in.
    /// </summary>
    private InMemoryPluginStore Backing { get; } = new();

    /// <summary>
    /// Builds the store of marks over the backing store.
    /// </summary>
    /// <returns>The store of marks.</returns>
    private VultrMarkStore Marks()
    {
        return new VultrMarkStore(Backing);
    }

    /// <summary>
    /// A mark that was never set is not set.
    /// </summary>
    [Fact]
    public async Task IsSet_NeverSet_IsFalse()
    {
        Assert.False(await Marks().IsSetAsync(First, VultrMark.Suspended, CancellationToken.None));
    }

    /// <summary>
    /// Setting a mark writes the key named by the domain, and setting it again changes nothing.
    /// </summary>
    [Fact]
    public async Task Set_Present_WritesTheKeyOnceHoweverOftenItIsRepeated()
    {
        var marks = Marks();

        await marks.SetAsync(First, VultrMark.Suspended, true, CancellationToken.None);
        await marks.SetAsync(First, VultrMark.Suspended, true, CancellationToken.None);

        Assert.True(await marks.IsSetAsync(First, VultrMark.Suspended, CancellationToken.None));
        Assert.Equal(
            VultrMarkKeys.SetValue,
            await Backing.GetAsync(VultrMarkKeys.For(First, VultrMark.Suspended), CancellationToken.None));
    }

    /// <summary>
    /// Clearing a mark removes it, leaves the other mark and the other instance alone, and is safe to repeat.
    /// </summary>
    [Fact]
    public async Task Set_Absent_RemovesOnlyThatMark()
    {
        var marks = Marks();
        await marks.SetAsync(First, VultrMark.Suspended, true, CancellationToken.None);
        await marks.SetAsync(First, VultrMark.Reinstalling, true, CancellationToken.None);
        await marks.SetAsync(Second, VultrMark.Suspended, true, CancellationToken.None);

        await marks.SetAsync(First, VultrMark.Suspended, false, CancellationToken.None);
        await marks.SetAsync(First, VultrMark.Suspended, false, CancellationToken.None);

        Assert.False(await marks.IsSetAsync(First, VultrMark.Suspended, CancellationToken.None));
        Assert.True(await marks.IsSetAsync(First, VultrMark.Reinstalling, CancellationToken.None));
        Assert.True(await marks.IsSetAsync(Second, VultrMark.Suspended, CancellationToken.None));
    }

    /// <summary>
    /// Clearing an instance removes every mark of it and none of another instance.
    /// </summary>
    [Fact]
    public async Task Clear_RemovesEveryMarkOfTheInstanceOnly()
    {
        var marks = Marks();
        await marks.SetAsync(First, VultrMark.Suspended, true, CancellationToken.None);
        await marks.SetAsync(First, VultrMark.Reinstalling, true, CancellationToken.None);
        await marks.SetAsync(Second, VultrMark.Reinstalling, true, CancellationToken.None);

        await marks.ClearAsync(First, CancellationToken.None);

        Assert.False(await marks.IsSetAsync(First, VultrMark.Suspended, CancellationToken.None));
        Assert.False(await marks.IsSetAsync(First, VultrMark.Reinstalling, CancellationToken.None));
        Assert.True(await marks.IsSetAsync(Second, VultrMark.Reinstalling, CancellationToken.None));
    }
}
