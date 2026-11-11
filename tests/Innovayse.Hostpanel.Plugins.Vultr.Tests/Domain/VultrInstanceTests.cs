using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Vultr.Domain;
using Innovayse.Hostpanel.Plugins.Vultr.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Vultr.Tests.Domain;

/// <summary>
/// What the plugin concludes from the state words of an instance.
/// </summary>
public sealed class VultrInstanceTests
{
    /// <summary>
    /// The id every sample instance has; synthetic.
    /// </summary>
    private static readonly Guid SampleId = new("5b3a7f2e-11c4-4d0e-9a8b-6f1d2c3e4a5b");

    /// <summary>
    /// Builds an instance in the given state.
    /// </summary>
    /// <param name="status">The status.</param>
    /// <param name="power">The power status.</param>
    /// <param name="server">The server status.</param>
    /// <param name="tags">The tags.</param>
    /// <returns>The instance.</returns>
    private static VultrInstance Instance(
        VultrInstanceStatus status,
        VultrPowerStatus power,
        VultrServerStatus server,
        params string[] tags)
    {
        return new VultrInstance(
            SampleId,
            "web-0142",
            status,
            power,
            server,
            "vc2-1c-1gb",
            215,
            "ewr",
            tags,
            "192.0.2.10",
            null,
            null,
            null,
            null);
    }

    /// <summary>
    /// The reference is the id as lower case text with hyphens.
    /// </summary>
    [Fact]
    public void Reference_IsTheIdAsText()
    {
        var instance = Instance(VultrInstanceStatus.Active, VultrPowerStatus.Running, VultrServerStatus.Ok);

        Assert.Equal("5b3a7f2e-11c4-4d0e-9a8b-6f1d2c3e4a5b", instance.Reference);
    }

    /// <summary>
    /// An instance can be acted on only when it is active and its server is up or reports nothing.
    /// </summary>
    /// <param name="status">The status.</param>
    /// <param name="server">The server status.</param>
    /// <param name="expected">Whether the instance is settled.</param>
    [Theory]
    [InlineData(VultrInstanceStatus.Active, VultrServerStatus.Ok, true)]
    [InlineData(VultrInstanceStatus.Active, VultrServerStatus.None, true)]
    [InlineData(VultrInstanceStatus.Active, VultrServerStatus.Locked, false)]
    [InlineData(VultrInstanceStatus.Active, VultrServerStatus.InstallingBooting, false)]
    [InlineData(VultrInstanceStatus.Active, VultrServerStatus.Unknown, false)]
    [InlineData(VultrInstanceStatus.Pending, VultrServerStatus.Ok, false)]
    [InlineData(VultrInstanceStatus.Resizing, VultrServerStatus.Ok, false)]
    [InlineData(VultrInstanceStatus.Suspended, VultrServerStatus.Ok, false)]
    [InlineData(VultrInstanceStatus.Unknown, VultrServerStatus.Ok, false)]
    public void IsSettled_FollowsStatusAndServerStatus(
        VultrInstanceStatus status,
        VultrServerStatus server,
        bool expected)
    {
        var instance = Instance(status, VultrPowerStatus.Running, server);

        Assert.Equal(expected, instance.IsSettled);
    }

    /// <summary>
    /// An instance is ready only when it is active, powered on and its server is up.
    /// </summary>
    [Fact]
    public void IsReady_NeedsActivePoweredOnAndUp()
    {
        Assert.True(Instance(VultrInstanceStatus.Active, VultrPowerStatus.Running, VultrServerStatus.Ok).IsReady);
        Assert.False(Instance(VultrInstanceStatus.Pending, VultrPowerStatus.Running, VultrServerStatus.Ok).IsReady);
        Assert.False(Instance(VultrInstanceStatus.Active, VultrPowerStatus.Stopped, VultrServerStatus.Ok).IsReady);
        Assert.False(Instance(VultrInstanceStatus.Active, VultrPowerStatus.Running, VultrServerStatus.None).IsReady);
    }

    /// <summary>
    /// The suspended tag marks the instance as suspended, and no other tag does.
    /// </summary>
    [Fact]
    public void IsSuspended_FollowsTheTag()
    {
        var tagged = Instance(
            VultrInstanceStatus.Active,
            VultrPowerStatus.Stopped,
            VultrServerStatus.Ok,
            "hostpanel-suspended");
        var other = Instance(VultrInstanceStatus.Active, VultrPowerStatus.Stopped, VultrServerStatus.Ok, "web");

        Assert.True(tagged.IsSuspended);
        Assert.False(other.IsSuspended);
    }

    /// <summary>
    /// The power state shown is running or stopped for a settled instance.
    /// </summary>
    [Fact]
    public void PowerState_SettledInstance_IsRunningOrStopped()
    {
        var running = Instance(VultrInstanceStatus.Active, VultrPowerStatus.Running, VultrServerStatus.Ok);
        var stopped = Instance(VultrInstanceStatus.Active, VultrPowerStatus.Stopped, VultrServerStatus.Ok);

        Assert.Equal(VirtualServerPowerState.Running, running.PowerState);
        Assert.Equal(VirtualServerPowerState.Stopped, stopped.PowerState);
    }

    /// <summary>
    /// The power state shown is provisioning for an instance that is created, moved or installed.
    /// </summary>
    /// <param name="status">The status.</param>
    /// <param name="server">The server status.</param>
    [Theory]
    [InlineData(VultrInstanceStatus.Pending, VultrServerStatus.None)]
    [InlineData(VultrInstanceStatus.Resizing, VultrServerStatus.Ok)]
    [InlineData(VultrInstanceStatus.Active, VultrServerStatus.InstallingBooting)]
    [InlineData(VultrInstanceStatus.Active, VultrServerStatus.Locked)]
    public void PowerState_InstanceBeingChanged_IsProvisioning(VultrInstanceStatus status, VultrServerStatus server)
    {
        var instance = Instance(status, VultrPowerStatus.Running, server);

        Assert.Equal(VirtualServerPowerState.Provisioning, instance.PowerState);
    }

    /// <summary>
    /// The suspended tag, and a suspension by the platform, win over the power state.
    /// </summary>
    [Fact]
    public void PowerState_Suspended_WinsOverEverythingElse()
    {
        var tagged = Instance(
            VultrInstanceStatus.Active,
            VultrPowerStatus.Running,
            VultrServerStatus.Ok,
            "hostpanel-suspended");
        var held = Instance(VultrInstanceStatus.Suspended, VultrPowerStatus.Running, VultrServerStatus.Ok);

        Assert.Equal(VirtualServerPowerState.Suspended, tagged.PowerState);
        Assert.Equal(VirtualServerPowerState.Suspended, held.PowerState);
    }

    /// <summary>
    /// An unknown power word has no state.
    /// </summary>
    [Fact]
    public void PowerState_UnknownPowerWord_IsNull()
    {
        var instance = Instance(VultrInstanceStatus.Active, VultrPowerStatus.Unknown, VultrServerStatus.Ok);

        Assert.Null(instance.PowerState);
    }
}
