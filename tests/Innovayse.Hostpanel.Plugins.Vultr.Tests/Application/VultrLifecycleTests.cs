using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.Vultr.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Vultr.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Vultr.Tests.Support;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Vultr.Tests.Application;

/// <summary>
/// Terminate, reinstall, change plan and reset the root password: a terminate really deletes and counts an instance as
/// gone only on the platform's own not found answer.
/// </summary>
public sealed class VultrLifecycleTests
{
    /// <summary>
    /// Gets the harness the test runs on.
    /// </summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>
    /// Builds a terminate context for an instance.
    /// </summary>
    /// <param name="reference">The reference of the instance.</param>
    /// <returns>The context.</returns>
    private static PanelTerminateContext Terminate(string reference)
    {
        return new PanelTerminateContext(ProviderHarness.Server(), ProviderHarness.Service(reference), "cancelled");
    }

    /// <summary>
    /// Builds a reinstall context for an instance.
    /// </summary>
    /// <param name="instance">The instance.</param>
    /// <param name="image">The image id.</param>
    /// <returns>The context.</returns>
    private static VirtualServerRebuildContext Rebuild(FakeInstance instance, string image)
    {
        return new VirtualServerRebuildContext(
            ProviderHarness.Server(),
            ProviderHarness.Service(ProviderHarness.Reference(instance)),
            image,
            ProviderHarness.SamplePassword);
    }

    /// <summary>
    /// Builds a plan change context for an instance.
    /// </summary>
    /// <param name="instance">The instance.</param>
    /// <param name="plan">The id of the plan.</param>
    /// <returns>The context.</returns>
    private static PanelChangePackageContext ChangePlan(FakeInstance instance, string plan)
    {
        return new PanelChangePackageContext(
            ProviderHarness.Server(),
            ProviderHarness.Service(ProviderHarness.Reference(instance)),
            new PanelPackage(plan));
    }

    /// <summary>
    /// A terminate deletes the instance, waits until the platform no longer holds it, and answers Succeeded.
    /// </summary>
    [Fact]
    public async Task Terminate_ExistingInstance_DeletesItAndWaitsUntilItIsGone()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");

        var result = await Harness.Provider.TerminateServerAsync(
            Terminate(ProviderHarness.Reference(instance)),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Empty(Harness.Cloud.Instances);
        Assert.Equal(1, Harness.Clock.Pauses);
    }

    /// <summary>
    /// A terminate clears the marks of the deleted instance, so the plugin store holds nothing of it.
    /// </summary>
    [Fact]
    public async Task Terminate_MarkedInstance_ClearsItsMarks()
    {
        var instance = Harness.Cloud.AddInstance("web-0142", "stopped");
        await Harness.MarkAsync(instance, VultrMark.Suspended);
        await Harness.MarkAsync(instance, VultrMark.Reinstalling);

        var result = await Harness.Provider.TerminateServerAsync(
            Terminate(ProviderHarness.Reference(instance)),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.False(await Harness.IsMarkedAsync(instance, VultrMark.Suspended));
        Assert.False(await Harness.IsMarkedAsync(instance, VultrMark.Reinstalling));
    }

    /// <summary>
    /// An instance the platform itself answers is not there is already terminated.
    /// </summary>
    [Fact]
    public async Task Terminate_InstanceTheCloudDoesNotHold_IsAlreadyApplied()
    {
        var result = await Harness.Provider.TerminateServerAsync(
            Terminate("00000000-0000-4000-8000-999999999999"),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal(1, Harness.Cloud.Count(HttpMethod.Delete, "instances/00000000-0000-4000-8000-999999999999"));
    }

    /// <summary>
    /// A reference the host never got from this plugin is already terminated, and nothing is sent.
    /// </summary>
    /// <param name="reference">The reference, or <see langword="null"/> for none.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("1042")]
    public async Task Terminate_ReferenceThatIsNotAnId_IsAlreadyAppliedWithoutARequest(string? reference)
    {
        var result = await Harness.Provider.TerminateServerAsync(
            new PanelTerminateContext(ProviderHarness.Server(), ProviderHarness.Service(reference), "cancelled"),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Empty(Harness.Cloud.Requests);
    }

    /// <summary>
    /// A not found answer that is not the platform's own, one of a proxy in front of it, is never taken for a deleted
    /// instance: the instance may still exist and be billed, so the call throws.
    /// </summary>
    /// <param name="body">The body of the answer.</param>
    [Theory]
    [InlineData("")]
    [InlineData("<html><body>404 Not Found</body></html>")]
    [InlineData("{\"error\":\"Invalid instance ID.\"}")]
    [InlineData("{\"error\":\"Invalid instance ID.\",\"status\":500}")]
    [InlineData("[\"status\",404]")]
    public async Task Terminate_NotFoundThatIsNotTheCloudsOwn_Throws(string body)
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        Harness.Cloud.Override = request => request.Method == HttpMethod.Delete
            ? new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new StringContent(body) }
            : null;

        await Assert.ThrowsAsync<VultrApiException>(
            () => Harness.Provider.TerminateServerAsync(
                Terminate(ProviderHarness.Reference(instance)),
                CancellationToken.None));

        Assert.Single(Harness.Cloud.Instances);
    }

    /// <summary>
    /// An API key that may not delete is a refusal, and the instance is still there.
    /// </summary>
    [Fact]
    public async Task Terminate_ForbiddenKey_IsRefusedWithAccessDenied()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        Harness.Cloud.Override = request => request.Method == HttpMethod.Delete
            ? FakeVultr.Error(HttpStatusCode.Forbidden)
            : null;

        var result = await Harness.Provider.TerminateServerAsync(
            Terminate(ProviderHarness.Reference(instance)),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
        Assert.Single(Harness.Cloud.Instances);
    }

    /// <summary>
    /// A delete the platform accepts but does not carry out within ninety seconds on the clock, which is thirty pauses
    /// of three seconds, is answered Pending, never counted as done: the instance is still there and its marks stay.
    /// </summary>
    [Fact]
    public async Task Terminate_InstanceStaysAfterTheDelete_IsPendingAfterTheBoundedWait()
    {
        var instance = Harness.Cloud.AddInstance("web-0142", "stopped");
        await Harness.MarkAsync(instance, VultrMark.Suspended);
        Harness.Cloud.ActionPolls = 1000;

        var result = await Harness.Provider.TerminateServerAsync(
            Terminate(ProviderHarness.Reference(instance)),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Pending, result.Outcome);
        Assert.Equal(30, Harness.Clock.Pauses);
        Assert.Equal(TimeSpan.FromSeconds(90), Harness.Clock.Elapsed);
        Assert.Single(Harness.Cloud.Instances);
        Assert.True(await Harness.IsMarkedAsync(instance, VultrMark.Suspended));
    }

    /// <summary>
    /// A reinstall of the system the instance runs calls the reinstall action, waits through the read that still shows
    /// the instance as it was and the one that shows it installing, and answers the password of the answer.
    /// </summary>
    [Fact]
    public async Task Rebuild_SameSystem_ReinstallsAndAnswersThePassword()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");

        var result = await Harness.Provider.RebuildServerAsync(Rebuild(instance, "215"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(FakeVultr.GeneratedPassword, result.Value!.GeneratedPassword);
        Assert.Equal(1, Harness.Cloud.Count(HttpMethod.Post, $"instances/{instance.Id}/reinstall"));
        Assert.Equal(0, Harness.Cloud.Count(HttpMethod.Patch, $"instances/{instance.Id}"));
        Assert.Equal(2, Harness.Clock.Pauses);
    }

    /// <summary>
    /// A reinstall the platform never shows is thrown after ninety seconds on the clock, because the plugin cannot tell
    /// it from a reinstall that did not happen.
    /// </summary>
    [Fact]
    public async Task Rebuild_ChangeNeverShows_Throws()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        Harness.Cloud.StaleReads = 1000;

        var thrown = await Assert.ThrowsAsync<VultrApiException>(
            () => Harness.Provider.RebuildServerAsync(Rebuild(instance, "215"), CancellationToken.None));

        Assert.Equal(VultrApiFailureKind.Unsettled, thrown.Kind);
        Assert.Equal(TimeSpan.FromSeconds(90), Harness.Clock.Elapsed);
    }

    /// <summary>
    /// A reinstall that ended leaves no mark, so the next rebuild runs.
    /// </summary>
    [Fact]
    public async Task Rebuild_Success_LeavesNoReinstallingMark()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");

        await Harness.Provider.RebuildServerAsync(Rebuild(instance, "215"), CancellationToken.None);

        Assert.False(await Harness.IsMarkedAsync(instance, VultrMark.Reinstalling));
    }

    /// <summary>
    /// A reinstall the platform refuses was not run, so it leaves no mark either.
    /// </summary>
    [Fact]
    public async Task Rebuild_RefusedByThePlatform_LeavesNoReinstallingMark()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        Harness.Cloud.Override = request => request.Path.EndsWith("/reinstall", StringComparison.Ordinal)
            ? FakeVultr.Error(HttpStatusCode.Forbidden)
            : null;

        var result = await Harness.Provider.RebuildServerAsync(Rebuild(instance, "215"), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
        Assert.False(await Harness.IsMarkedAsync(instance, VultrMark.Reinstalling));
    }

    /// <summary>
    /// A reinstall whose end was never seen keeps its mark, and the host's retry does not erase the disk a second time:
    /// it is answered Other without a call and clears the mark, so a new rebuild runs and answers a password.
    /// </summary>
    [Fact]
    public async Task Rebuild_RetryAfterATimeout_DoesNotReinstallAgain()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        Harness.Cloud.StaleReads = 1000;
        await Assert.ThrowsAsync<VultrApiException>(
            () => Harness.Provider.RebuildServerAsync(Rebuild(instance, "215"), CancellationToken.None));
        Assert.True(await Harness.IsMarkedAsync(instance, VultrMark.Reinstalling));

        var retry = await Harness.Provider.RebuildServerAsync(Rebuild(instance, "215"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, retry.Outcome);
        Assert.Equal(PanelRefusalReason.Other, retry.Reason);
        Assert.Equal(1, Harness.Cloud.Count(HttpMethod.Post, $"instances/{instance.Id}/reinstall"));
        Assert.False(await Harness.IsMarkedAsync(instance, VultrMark.Reinstalling));
    }

    /// <summary>
    /// A retry that finds the instance still changing state is thrown, so the host asks again, and keeps the mark.
    /// </summary>
    [Fact]
    public async Task Rebuild_RetryWhileTheInstanceIsStillChanging_ThrowsAndKeepsTheMark()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        await Harness.MarkAsync(instance, VultrMark.Reinstalling);
        instance.Status = "pending";

        var thrown = await Assert.ThrowsAsync<VultrApiException>(
            () => Harness.Provider.RebuildServerAsync(Rebuild(instance, "215"), CancellationToken.None));

        Assert.Equal(VultrApiFailureKind.Unsettled, thrown.Kind);
        Assert.True(await Harness.IsMarkedAsync(instance, VultrMark.Reinstalling));
        Assert.Equal(0, Harness.Cloud.Count(HttpMethod.Post, $"instances/{instance.Id}/reinstall"));
    }

    /// <summary>
    /// An answer that carries no password is refused with Other, not answered with an empty password, which would read
    /// as the requested password having been applied. The warning names the service only.
    /// </summary>
    /// <param name="image">The image id: the system the instance runs, or another one.</param>
    [Theory]
    [InlineData("215")]
    [InlineData("477")]
    public async Task Rebuild_AnswerWithoutAPassword_IsRefusedWithOther(string image)
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        Harness.Cloud.OmitPassword = true;

        var result = await Harness.Provider.RebuildServerAsync(Rebuild(instance, image), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        var warning = Assert.Single(Harness.Log.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.Equal("Vultr reinstall of service 42 answered no root password.", warning.Text);
    }

    /// <summary>
    /// A rebuild from another system installs that system through the update call and sends no reinstall.
    /// </summary>
    [Fact]
    public async Task Rebuild_OtherSystem_InstallsItThroughTheUpdate()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");

        var result = await Harness.Provider.RebuildServerAsync(Rebuild(instance, "477"), CancellationToken.None);

        var update = Assert.Single(Harness.Cloud.Requests, request => request.Method == HttpMethod.Patch);
        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Contains("\"os_id\":477", update.Body, StringComparison.Ordinal);
        Assert.Equal(477, instance.OsId);
        Assert.Equal(0, Harness.Cloud.Count(HttpMethod.Post, $"instances/{instance.Id}/reinstall"));
        Assert.Equal(FakeVultr.GeneratedPassword, result.Value!.GeneratedPassword);
    }

    /// <summary>
    /// An image that cannot be installed is refused as unknown and nothing is erased.
    /// </summary>
    /// <param name="image">The image id.</param>
    [Theory]
    [InlineData("ubuntu")]
    [InlineData("999")]
    [InlineData("159")]
    public async Task Rebuild_ImageThatCannotBeInstalled_IsRefusedWithImageUnknown(string image)
    {
        var instance = Harness.Cloud.AddInstance("web-0142");

        var result = await Harness.Provider.RebuildServerAsync(Rebuild(instance, image), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.ImageUnknown, result.Reason);
        Assert.Equal(0, Harness.Cloud.Requests.Count(request => request.Method != HttpMethod.Get));
    }

    /// <summary>
    /// A suspended instance is not reinstalled.
    /// </summary>
    [Fact]
    public async Task Rebuild_SuspendedInstance_IsRefusedWithAccessDenied()
    {
        var instance = Harness.Cloud.AddInstance("web-0142", "stopped");
        await Harness.MarkAsync(instance, VultrMark.Suspended);

        var result = await Harness.Provider.RebuildServerAsync(Rebuild(instance, "215"), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
        Assert.Equal(0, Harness.Cloud.Count(HttpMethod.Post, $"instances/{instance.Id}/reinstall"));
    }

    /// <summary>
    /// A reinstall repeats the work every time it is asked, as the contract says.
    /// </summary>
    [Fact]
    public async Task Rebuild_Repeated_ReinstallsEveryTime()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");

        await Harness.Provider.RebuildServerAsync(Rebuild(instance, "215"), CancellationToken.None);
        await Harness.Provider.RebuildServerAsync(Rebuild(instance, "215"), CancellationToken.None);

        Assert.Equal(2, Harness.Cloud.Count(HttpMethod.Post, $"instances/{instance.Id}/reinstall"));
    }

    /// <summary>
    /// A move to a larger plan is sent once and waits until the platform shows the instance on the new plan.
    /// </summary>
    [Fact]
    public async Task ChangePlan_LargerPlan_MovesAndWaitsUntilItSettles()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");

        var result = await Harness.Provider.ChangePlanAsync(ChangePlan(instance, "vc2-4c-8gb"), CancellationToken.None);

        var update = Assert.Single(Harness.Cloud.Requests, request => request.Method == HttpMethod.Patch);
        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Contains("\"plan\":\"vc2-4c-8gb\"", update.Body, StringComparison.Ordinal);
        Assert.Equal("vc2-4c-8gb", instance.Plan);
        Assert.Equal(1, Harness.Clock.Pauses);
    }

    /// <summary>
    /// An instance already on the plan is already moved, and nothing is sent.
    /// </summary>
    [Fact]
    public async Task ChangePlan_SamePlan_IsAlreadyApplied()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");

        var result = await Harness.Provider.ChangePlanAsync(ChangePlan(instance, "vc2-1c-1gb"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal(0, Harness.Cloud.Count(HttpMethod.Patch, $"instances/{instance.Id}"));
    }

    /// <summary>
    /// An instance that is still resizing towards the plan is not reported as moved before it has settled: the
    /// answer is Pending and nothing is sent.
    /// </summary>
    [Fact]
    public async Task ChangePlan_SamePlanWhileResizing_IsPending()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        instance.Status = "resizing";

        var result = await Harness.Provider.ChangePlanAsync(ChangePlan(instance, "vc2-1c-1gb"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Pending, result.Outcome);
        Assert.Equal(0, Harness.Cloud.Count(HttpMethod.Patch, $"instances/{instance.Id}"));
    }

    /// <summary>
    /// A move the platform accepted but has not settled when the wait of ninety seconds ends is Pending, not thrown:
    /// the host repeats the call, which sends nothing again.
    /// </summary>
    [Fact]
    public async Task ChangePlan_NeverSettlesWithinTheWait_IsPending()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        Harness.Cloud.ActionPolls = 1000;

        var result = await Harness.Provider.ChangePlanAsync(ChangePlan(instance, "vc2-4c-8gb"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Pending, result.Outcome);
        Assert.Equal(TimeSpan.FromSeconds(90), Harness.Clock.Elapsed);
        Assert.Equal(1, Harness.Cloud.Count(HttpMethod.Patch, $"instances/{instance.Id}"));
        Assert.True(await Harness.IsMarkedAsync(instance, VultrMark.ChangingPlan));
    }

    /// <summary>
    /// The repeat of a move that is Pending sends no second move while the platform still shows the old plan, and
    /// answers AlreadyApplied, clearing the mark, once the plan is shown.
    /// </summary>
    [Fact]
    public async Task ChangePlan_RepeatWhileNotYetShown_SendsNothingAndThenIsAlreadyApplied()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        Harness.Cloud.ActionPolls = 1000;
        var first = await Harness.Provider.ChangePlanAsync(ChangePlan(instance, "vc2-4c-8gb"), CancellationToken.None);

        var again = await Harness.Provider.ChangePlanAsync(ChangePlan(instance, "vc2-4c-8gb"), CancellationToken.None);
        instance.Pending = 0;
        var done = await Harness.Provider.ChangePlanAsync(ChangePlan(instance, "vc2-4c-8gb"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Pending, first.Outcome);
        Assert.Equal(PanelOperationOutcome.Pending, again.Outcome);
        Assert.Equal(PanelOperationOutcome.AlreadyApplied, done.Outcome);
        Assert.Equal(1, Harness.Cloud.Count(HttpMethod.Patch, $"instances/{instance.Id}"));
        Assert.False(await Harness.IsMarkedAsync(instance, VultrMark.ChangingPlan));
    }

    /// <summary>
    /// A move the platform refuses leaves no mark.
    /// </summary>
    [Fact]
    public async Task ChangePlan_RefusedByThePlatform_LeavesNoMark()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        Harness.Cloud.Override = request => request.Method == HttpMethod.Patch
            ? FakeVultr.Error(HttpStatusCode.Forbidden)
            : null;

        var result = await Harness.Provider.ChangePlanAsync(ChangePlan(instance, "vc2-4c-8gb"), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
        Assert.False(await Harness.IsMarkedAsync(instance, VultrMark.ChangingPlan));
    }

    /// <summary>
    /// The repeat of a terminate that was Pending sends the delete again and ends Succeeded once the platform has
    /// removed the instance.
    /// </summary>
    [Fact]
    public async Task Terminate_RepeatAfterPending_EndsSucceeded()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        Harness.Cloud.ActionPolls = 1000;
        var first = await Harness.Provider.TerminateServerAsync(
            Terminate(ProviderHarness.Reference(instance)),
            CancellationToken.None);
        Harness.Cloud.ActionPolls = 1;

        var repeat = await Harness.Provider.TerminateServerAsync(
            Terminate(ProviderHarness.Reference(instance)),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Pending, first.Outcome);
        Assert.Equal(PanelOperationOutcome.Succeeded, repeat.Outcome);
        Assert.Empty(Harness.Cloud.Instances);
    }

    /// <summary>
    /// A plan with a smaller disk is refused, because a disk cannot shrink.
    /// </summary>
    [Fact]
    public async Task ChangePlan_SmallerDisk_IsRefusedWithOther()
    {
        var instance = Harness.Cloud.AddInstance("web-0142", plan: "vc2-4c-8gb");

        var result = await Harness.Provider.ChangePlanAsync(ChangePlan(instance, "vc2-1c-1gb"), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.Equal(0, Harness.Cloud.Count(HttpMethod.Patch, $"instances/{instance.Id}"));
    }

    /// <summary>
    /// A plan that does not exist, or that the region of the instance does not offer, is refused as unknown.
    /// </summary>
    /// <param name="plan">The id of the plan.</param>
    [Theory]
    [InlineData("vc2-9c-99gb")]
    [InlineData("vc2-1c-512mb")]
    public async Task ChangePlan_PlanThatCannotBeOrdered_IsRefusedWithPackageUnknown(string plan)
    {
        var instance = Harness.Cloud.AddInstance("web-0142");

        var result = await Harness.Provider.ChangePlanAsync(ChangePlan(instance, plan), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.PackageUnknown, result.Reason);
        Assert.Equal(0, Harness.Cloud.Count(HttpMethod.Patch, $"instances/{instance.Id}"));
    }

    /// <summary>
    /// The plans of the region of the instance decide, not the region of the settings.
    /// </summary>
    [Fact]
    public async Task ChangePlan_PlanOfTheRegionOfTheInstance_IsOrderable()
    {
        var instance = Harness.Cloud.AddInstance("web-0142", plan: "vc2-1c-512mb");
        instance.Region = "fra";

        var result = await Harness.Provider.ChangePlanAsync(ChangePlan(instance, "vc2-1c-1gb"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal("vc2-1c-1gb", instance.Plan);
    }

    /// <summary>
    /// A suspended instance is not moved.
    /// </summary>
    [Fact]
    public async Task ChangePlan_SuspendedInstance_IsRefusedWithAccessDenied()
    {
        var instance = Harness.Cloud.AddInstance("web-0142", "stopped");
        await Harness.MarkAsync(instance, VultrMark.Suspended);

        var result = await Harness.Provider.ChangePlanAsync(ChangePlan(instance, "vc2-2c-4gb"), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
    }

    /// <summary>
    /// The plugin has no call to reset a root password, so a known instance answers NotSupported and nothing is
    /// changed.
    /// </summary>
    [Fact]
    public async Task ResetRootPassword_KnownInstance_IsNotSupported()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        var context = ProviderHarness.On(instance);

        var result = await Harness.Provider.ResetRootPasswordAsync(
            new PanelChangePasswordContext(context.Server, context.Service, ProviderHarness.SamplePassword),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotSupported, result.Outcome);
        Assert.Equal(0, Harness.Cloud.Requests.Count(request => request.Method != HttpMethod.Get));
    }

    /// <summary>
    /// A completed plan change is logged with the service id and nothing else about the instance.
    /// </summary>
    [Fact]
    public async Task ChangePlan_Success_LogsTheServiceIdOnly()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");

        await Harness.Provider.ChangePlanAsync(ChangePlan(instance, "vc2-2c-4gb"), CancellationToken.None);

        var line = Assert.Single(Harness.Log.Entries, entry => entry.Level == LogLevel.Information);
        Assert.Equal("Vultr instance of service 42 moved to another plan.", line.Text);
        Assert.DoesNotContain("vc2-2c-4gb", line.Text, StringComparison.Ordinal);
    }
}
