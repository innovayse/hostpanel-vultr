using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Vultr.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Vultr.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Vultr.Tests.Support;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Vultr.Tests.Application;

/// <summary>
/// Start, stop, reboot, suspend and unsuspend: the state is read first, a repeat is a success, and a suspended instance
/// is kept off.
/// </summary>
public sealed class VultrPowerTests
{
    /// <summary>
    /// Gets the harness the test runs on.
    /// </summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>
    /// Builds a suspend context for an instance.
    /// </summary>
    /// <param name="instance">The instance.</param>
    /// <returns>The context.</returns>
    private static PanelSuspendContext Suspend(FakeInstance instance)
    {
        var service = ProviderHarness.Service(ProviderHarness.Reference(instance));
        return new PanelSuspendContext(ProviderHarness.Server(), service, "overdue");
    }

    /// <summary>
    /// Starting a stopped instance powers it on and waits until the platform shows it running.
    /// </summary>
    [Fact]
    public async Task Start_StoppedInstance_PowersOnAndWaitsForIt()
    {
        var instance = Harness.Cloud.AddInstance("web-0142", "stopped");
        Harness.Cloud.ActionPolls = 2;

        var result = await Harness.Provider.StartServerAsync(ProviderHarness.On(instance), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal("running", instance.Power);
        Assert.Equal(2, Harness.Clock.Pauses);
    }

    /// <summary>
    /// A running instance is not started again.
    /// </summary>
    [Fact]
    public async Task Start_RunningInstance_IsAlreadyApplied()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");

        var result = await Harness.Provider.StartServerAsync(ProviderHarness.On(instance), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal(0, Harness.Cloud.Count(HttpMethod.Post, $"instances/{instance.Id}/start"));
    }

    /// <summary>
    /// A suspended instance is refused with AccessDenied and nothing is sent to start it.
    /// </summary>
    [Fact]
    public async Task Start_SuspendedInstance_IsRefusedWithAccessDenied()
    {
        var instance = Harness.Cloud.AddInstance("web-0142", "stopped");
        await Harness.MarkAsync(instance, VultrMark.Suspended);

        var result = await Harness.Provider.StartServerAsync(ProviderHarness.On(instance), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
        Assert.Equal(0, Harness.Cloud.Count(HttpMethod.Post, $"instances/{instance.Id}/start"));
    }

    /// <summary>
    /// An instance that is still being changed is thrown, not acted on, so the host retries when it has settled.
    /// </summary>
    /// <param name="server">The server status of the instance.</param>
    [Theory]
    [InlineData("installingbooting")]
    [InlineData("locked")]
    [InlineData("surprise")]
    public async Task Start_InstanceThatIsNotSettled_Throws(string server)
    {
        var instance = Harness.Cloud.AddInstance("web-0142", "stopped");
        instance.Server = server;

        var thrown = await Assert.ThrowsAsync<VultrApiException>(
            () => Harness.Provider.StartServerAsync(ProviderHarness.On(instance), CancellationToken.None));

        Assert.Equal(VultrApiFailureKind.Unsettled, thrown.Kind);
        Assert.Equal(0, Harness.Cloud.Count(HttpMethod.Post, $"instances/{instance.Id}/start"));
    }

    /// <summary>
    /// A start that the platform does not show within the bounded wait is answered Pending after ninety seconds on the
    /// clock, which is thirty pauses of three seconds, so the host repeats the call.
    /// </summary>
    [Fact]
    public async Task Start_NeverShownRunning_IsPendingAfterTheBoundedWait()
    {
        var instance = Harness.Cloud.AddInstance("web-0142", "stopped");
        Harness.Cloud.ActionPolls = 1000;

        var result = await Harness.Provider.StartServerAsync(ProviderHarness.On(instance), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Pending, result.Outcome);
        Assert.Equal(30, Harness.Clock.Pauses);
        Assert.Equal(TimeSpan.FromSeconds(90), Harness.Clock.Elapsed);
    }

    /// <summary>
    /// A reference that is not an instance id is an instance the platform does not hold.
    /// </summary>
    [Fact]
    public async Task Start_ReferenceThatIsNotAnId_IsNotFoundWithoutARequest()
    {
        var context = new PanelAccountContext(ProviderHarness.Server(), ProviderHarness.Service("42"));

        var result = await Harness.Provider.StartServerAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
        Assert.Empty(Harness.Cloud.Requests);
    }

    /// <summary>
    /// Stopping a running instance halts it and waits until the platform shows it stopped.
    /// </summary>
    [Fact]
    public async Task Stop_RunningInstance_HaltsAndWaitsForIt()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");

        var result = await Harness.Provider.StopServerAsync(ProviderHarness.On(instance), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal("stopped", instance.Power);
        Assert.Equal(1, Harness.Clock.Pauses);
    }

    /// <summary>
    /// A stopped instance is not halted again.
    /// </summary>
    [Fact]
    public async Task Stop_StoppedInstance_IsAlreadyApplied()
    {
        var instance = Harness.Cloud.AddInstance("web-0142", "stopped");

        var result = await Harness.Provider.StopServerAsync(ProviderHarness.On(instance), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal(0, Harness.Cloud.Count(HttpMethod.Post, $"instances/{instance.Id}/halt"));
    }

    /// <summary>
    /// A reboot of a running instance is sent once and does not wait, because the platform shows no state that changes.
    /// </summary>
    [Fact]
    public async Task Reboot_RunningInstance_RestartsWithoutWaiting()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");

        var result = await Harness.Provider.RebootServerAsync(ProviderHarness.On(instance), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(1, Harness.Cloud.Count(HttpMethod.Post, $"instances/{instance.Id}/reboot"));
        Assert.Equal(0, Harness.Clock.Pauses);
    }

    /// <summary>
    /// A reboot repeats the work every time it is asked.
    /// </summary>
    [Fact]
    public async Task Reboot_Repeated_RestartsEveryTime()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");

        await Harness.Provider.RebootServerAsync(ProviderHarness.On(instance), CancellationToken.None);
        await Harness.Provider.RebootServerAsync(ProviderHarness.On(instance), CancellationToken.None);

        Assert.Equal(2, Harness.Cloud.Count(HttpMethod.Post, $"instances/{instance.Id}/reboot"));
    }

    /// <summary>
    /// A stopped instance is started, not restarted, so the reboot is refused with Other.
    /// </summary>
    [Fact]
    public async Task Reboot_StoppedInstance_IsRefusedWithOther()
    {
        var instance = Harness.Cloud.AddInstance("web-0142", "stopped");

        var result = await Harness.Provider.RebootServerAsync(ProviderHarness.On(instance), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.Equal(0, Harness.Cloud.Count(HttpMethod.Post, $"instances/{instance.Id}/reboot"));
    }

    /// <summary>
    /// A suspended instance is not rebooted.
    /// </summary>
    [Fact]
    public async Task Reboot_SuspendedInstance_IsRefusedWithAccessDenied()
    {
        var instance = Harness.Cloud.AddInstance("web-0142", "stopped");
        await Harness.MarkAsync(instance, VultrMark.Suspended);

        var result = await Harness.Provider.RebootServerAsync(ProviderHarness.On(instance), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
    }

    /// <summary>
    /// A suspension marks the instance in the plugin store first and halts it second, and writes no tag, so a client
    /// cannot start it between the two steps and no tag of the instance is replaced.
    /// </summary>
    [Fact]
    public async Task Suspend_RunningInstance_MarksBeforeItHaltsAndLeavesTheTagsAlone()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        instance.Tags.Add("customer-tag");

        var result = await Harness.Provider.SuspendServerAsync(Suspend(instance), CancellationToken.None);

        var changes = Harness.Cloud.Requests.Where(request => request.Method != HttpMethod.Get).ToList();
        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Single(changes);
        Assert.EndsWith("/halt", changes[0].Path, StringComparison.Ordinal);
        Assert.True(await Harness.IsMarkedAsync(instance, VultrMark.Suspended));
        Assert.False(await Harness.IsMarkedAsync(instance, VultrMark.Reinstalling));
        Assert.Equal(new[] { "hostpanel-service-42", "customer-tag" }, instance.Tags);
        Assert.Equal("stopped", instance.Power);
    }

    /// <summary>
    /// A stopped instance is only marked.
    /// </summary>
    [Fact]
    public async Task Suspend_StoppedInstance_OnlyMarks()
    {
        var instance = Harness.Cloud.AddInstance("web-0142", "stopped");

        var result = await Harness.Provider.SuspendServerAsync(Suspend(instance), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.True(await Harness.IsMarkedAsync(instance, VultrMark.Suspended));
        Assert.Equal(0, Harness.Cloud.Count(HttpMethod.Post, $"instances/{instance.Id}/halt"));
    }

    /// <summary>
    /// A suspension whose halt failed leaves the mark in place, and the retry finishes the halt.
    /// </summary>
    [Fact]
    public async Task Suspend_HaltFailsOnce_RetryFinishesTheHalt()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        Harness.Cloud.Override = request => request.Path.EndsWith("/halt", StringComparison.Ordinal)
            ? FakeVultr.Error(HttpStatusCode.InternalServerError)
            : null;

        await Assert.ThrowsAsync<VultrApiException>(
            () => Harness.Provider.SuspendServerAsync(Suspend(instance), CancellationToken.None));
        Harness.Cloud.Override = null;
        var retry = await Harness.Provider.SuspendServerAsync(Suspend(instance), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, retry.Outcome);
        Assert.Equal("stopped", instance.Power);
        Assert.True(await Harness.IsMarkedAsync(instance, VultrMark.Suspended));
    }

    /// <summary>
    /// Lifting a suspension clears the mark only, leaves the tags alone, and does not start the instance.
    /// </summary>
    [Fact]
    public async Task Unsuspend_SuspendedInstance_ClearsTheMarkAndLeavesItStopped()
    {
        var instance = Harness.Cloud.AddInstance("web-0142", "stopped");
        await Harness.MarkAsync(instance, VultrMark.Suspended);
        instance.Tags.Add("customer-tag");

        var result = await Harness.Provider.UnsuspendServerAsync(ProviderHarness.On(instance), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(new[] { "hostpanel-service-42", "customer-tag" }, instance.Tags);
        Assert.Equal("stopped", instance.Power);
        Assert.Equal(0, Harness.Cloud.Count(HttpMethod.Post, $"instances/{instance.Id}/start"));
    }

    /// <summary>
    /// An instance that is not suspended is already unsuspended.
    /// </summary>
    [Fact]
    public async Task Unsuspend_InstanceThatIsNotSuspended_IsAlreadyApplied()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");

        var result = await Harness.Provider.UnsuspendServerAsync(ProviderHarness.On(instance), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
    }

    /// <summary>
    /// A power change is logged with the service id and nothing else about the instance.
    /// </summary>
    [Fact]
    public async Task Stop_Success_LogsTheServiceIdOnly()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");

        await Harness.Provider.StopServerAsync(ProviderHarness.On(instance), CancellationToken.None);

        var line = Assert.Single(Harness.Log.Entries, entry => entry.Level == LogLevel.Information);
        Assert.Equal("Vultr instance of service 42 halted.", line.Text);
    }

    /// <summary>
    /// A halt that the platform does not show within the bounded wait is answered Pending after ninety seconds.
    /// </summary>
    [Fact]
    public async Task Stop_NeverShownStopped_IsPendingAfterTheBoundedWait()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        Harness.Cloud.ActionPolls = 1000;

        var result = await Harness.Provider.StopServerAsync(ProviderHarness.On(instance), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Pending, result.Outcome);
        Assert.Equal(30, Harness.Clock.Pauses);
        Assert.Equal(TimeSpan.FromSeconds(90), Harness.Clock.Elapsed);
    }

    /// <summary>
    /// The repeat of a start that was Pending finds the instance running and answers AlreadyApplied without a second
    /// call.
    /// </summary>
    [Fact]
    public async Task Start_RepeatAfterPending_IsAlreadyApplied()
    {
        var instance = Harness.Cloud.AddInstance("web-0142", "stopped");
        Harness.Cloud.ActionPolls = 1000;
        var first = await Harness.Provider.StartServerAsync(ProviderHarness.On(instance), CancellationToken.None);
        instance.Pending = 0;

        var repeat = await Harness.Provider.StartServerAsync(ProviderHarness.On(instance), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Pending, first.Outcome);
        Assert.Equal(PanelOperationOutcome.AlreadyApplied, repeat.Outcome);
        Assert.Equal(1, Harness.Cloud.Count(HttpMethod.Post, $"instances/{instance.Id}/start"));
    }

    /// <summary>
    /// A suspension whose halt the platform does not show in time is answered Pending with the mark in place, and the
    /// repeat that finds the instance halted is AlreadyApplied.
    /// </summary>
    [Fact]
    public async Task Suspend_HaltNeverShown_IsPendingAndTheRepeatIsAlreadyApplied()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        Harness.Cloud.ActionPolls = 1000;

        var first = await Harness.Provider.SuspendServerAsync(Suspend(instance), CancellationToken.None);
        instance.Pending = 0;
        var repeat = await Harness.Provider.SuspendServerAsync(Suspend(instance), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Pending, first.Outcome);
        Assert.True(await Harness.IsMarkedAsync(instance, VultrMark.Suspended));
        Assert.Equal(PanelOperationOutcome.AlreadyApplied, repeat.Outcome);
        Assert.Equal(1, Harness.Cloud.Count(HttpMethod.Post, $"instances/{instance.Id}/halt"));
    }
}
