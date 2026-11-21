using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.Vultr.Domain;
using Innovayse.Hostpanel.Plugins.Vultr.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Vultr.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Vultr.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Vultr.Tests.Application;

/// <summary>
/// The snapshots of an instance: they are told from the snapshots of the rest of the account by their description, a
/// snapshot is taken in the background and answered Pending until it exists, a restore and a delete touch only the
/// snapshots of the instance, and the SDK's own contract checks hold.
/// </summary>
public sealed class VultrSnapshotTests
{
    /// <summary>
    /// Gets the harness the test runs on.
    /// </summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>
    /// Builds the context of a snapshot to take.
    /// </summary>
    /// <param name="instance">The instance.</param>
    /// <param name="name">The name of the snapshot.</param>
    /// <returns>The context.</returns>
    private static VirtualServerRestorePointCreateContext Take(FakeInstance instance, string name)
    {
        return new VirtualServerRestorePointCreateContext(
            ProviderHarness.Server(),
            ProviderHarness.Service(ProviderHarness.Reference(instance)),
            name);
    }

    /// <summary>
    /// Builds the context of an operation on one snapshot.
    /// </summary>
    /// <param name="instance">The instance.</param>
    /// <param name="snapshotId">The id of the snapshot.</param>
    /// <returns>The context.</returns>
    private static VirtualServerRestorePointContext On(FakeInstance instance, string snapshotId)
    {
        return new VirtualServerRestorePointContext(
            ProviderHarness.Server(),
            ProviderHarness.Service(ProviderHarness.Reference(instance)),
            snapshotId);
    }

    /// <summary>
    /// Lists the restore calls the platform received.
    /// </summary>
    /// <returns>The requests.</returns>
    private List<RecordedRequest> RestoreRequests()
    {
        return Harness.Cloud.Requests
            .Where(request => request.Path.EndsWith("/restore", StringComparison.Ordinal))
            .ToList();
    }

    /// <summary>
    /// Adds a snapshot the platform already holds.
    /// </summary>
    /// <param name="instance">The instance it was taken of.</param>
    /// <param name="name">The name the host chose.</param>
    /// <param name="status">The status word.</param>
    /// <returns>The snapshot.</returns>
    private FakeSnapshot AddSnapshot(FakeInstance instance, string name, string status = "complete")
    {
        var snapshot = new FakeSnapshot
        {
            Id = "snap-" + (Harness.Cloud.Snapshots.Count + 1),
            Description = VultrSnapshotDescriptions.For(instance.Id, name),
            Status = status,
        };
        Harness.Cloud.Snapshots.Add(snapshot);
        return snapshot;
    }

    /// <summary>
    /// The list holds the finished snapshots of the instance, named as the host named them, and leaves out the ones of
    /// another instance, one taken by hand and one still being taken. The SDK's listing check holds.
    /// </summary>
    [Fact]
    public async Task List_HoldsOnlyTheFinishedSnapshotsOfTheInstance()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        var other = Harness.Cloud.AddInstance("web-0143");
        var own = AddSnapshot(instance, "before-upgrade");
        AddSnapshot(instance, "still-running", "pending");
        AddSnapshot(other, "of-another");
        Harness.Cloud.Snapshots.Add(
            new FakeSnapshot { Id = "by-hand", Description = "made in the portal", Status = "complete" });

        var points = await VirtualServerContract.AssertSnapshotsAreWellFormedAsync(
            Harness.Provider,
            ProviderHarness.On(instance),
            CancellationToken.None);

        var point = Assert.Single(points);
        Assert.Equal(own.Id, point.Id);
        Assert.Equal("before-upgrade", point.Name);
        Assert.Equal(2048L, point.SizeBytes);
        Assert.Equal(new DateTimeOffset(2026, 11, 11, 9, 0, 0, TimeSpan.Zero), point.CreatedAt);
    }

    /// <summary>
    /// The list follows the platform's cursors, so a snapshot on a later page is found.
    /// </summary>
    [Fact]
    public async Task List_FollowsThePagesOfTheAccount()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        Harness.Cloud.PageLimit = 2;
        for (var index = 0; index < 5; index++)
        {
            AddSnapshot(instance, "snap-name-" + index);
        }

        var result = await Harness.Provider.ListSnapshotsAsync(ProviderHarness.On(instance), CancellationToken.None);

        Assert.Equal(5, result.Value!.Count);
    }

    /// <summary>
    /// A list for an instance the platform does not hold answers NotFound.
    /// </summary>
    [Fact]
    public async Task List_UnknownInstance_IsNotFound()
    {
        var result = await Harness.Provider.ListSnapshotsAsync(ProviderHarness.OnUnknown(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
    }

    /// <summary>
    /// A create asks the platform for the snapshot once, with the description that names the instance and the name, and
    /// answers Pending; the repeats answer Pending without a second snapshot until the platform has finished it, and
    /// then AlreadyApplied.
    /// </summary>
    [Fact]
    public async Task Create_TakesOneSnapshotAndIsPendingUntilItIsComplete()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");

        var first = await VirtualServerContract.AssertCreateSnapshotIsIdempotentAsync(
            Harness.Provider,
            Take(instance, "nightly"),
            3,
            CancellationToken.None);
        var snapshot = Assert.Single(Harness.Cloud.Snapshots);
        snapshot.Status = "complete";
        var later = await Harness.Provider.CreateSnapshotAsync(Take(instance, "nightly"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Pending, first.Outcome);
        Assert.Equal($"hostpanel-{instance.Id}-nightly", snapshot.Description);
        Assert.Equal(1, Harness.Cloud.Count(HttpMethod.Post, "snapshots"));
        Assert.Equal(PanelOperationOutcome.AlreadyApplied, later.Outcome);
        Assert.Equal(1, Harness.Cloud.Count(HttpMethod.Post, "snapshots"));
    }

    /// <summary>
    /// When several snapshots carry the description, a finished one wins over one being taken, and that over one in a
    /// state the plugin does not know, whatever order the platform lists them in.
    /// </summary>
    /// <param name="first">The status of the snapshot listed first.</param>
    /// <param name="second">The status of the snapshot listed second.</param>
    /// <param name="expected">The outcome.</param>
    [Theory]
    [InlineData("surprise", "complete", PanelOperationOutcome.AlreadyApplied)]
    [InlineData("complete", "surprise", PanelOperationOutcome.AlreadyApplied)]
    [InlineData("surprise", "pending", PanelOperationOutcome.Pending)]
    [InlineData("pending", "complete", PanelOperationOutcome.AlreadyApplied)]
    [InlineData("complete", "pending", PanelOperationOutcome.AlreadyApplied)]
    public async Task Create_SeveralSnapshotsWithTheDescription_PrefersCompleteThenPending(
        string first,
        string second,
        PanelOperationOutcome expected)
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        AddSnapshot(instance, "nightly", first);
        AddSnapshot(instance, "nightly", second);

        var result = await Harness.Provider.CreateSnapshotAsync(Take(instance, "nightly"), CancellationToken.None);

        Assert.Equal(expected, result.Outcome);
        Assert.Equal(2, Harness.Cloud.Snapshots.Count);
    }

    /// <summary>
    /// A snapshot of another name is another snapshot.
    /// </summary>
    [Fact]
    public async Task Create_AnotherName_TakesAnotherSnapshot()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        AddSnapshot(instance, "nightly");

        var result = await Harness.Provider.CreateSnapshotAsync(Take(instance, "weekly"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Pending, result.Outcome);
        Assert.Equal(2, Harness.Cloud.Snapshots.Count);
    }

    /// <summary>
    /// A snapshot of the same name that belongs to another instance does not stand in for this one.
    /// </summary>
    [Fact]
    public async Task Create_SameNameOnAnotherInstance_TakesTheSnapshot()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        var other = Harness.Cloud.AddInstance("web-0143");
        AddSnapshot(other, "nightly");

        var result = await Harness.Provider.CreateSnapshotAsync(Take(instance, "nightly"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Pending, result.Outcome);
        Assert.Equal(1, Harness.Cloud.Count(HttpMethod.Post, "snapshots"));
    }

    /// <summary>
    /// A name the plugin cannot keep in a description is refused with Other and nothing is sent.
    /// </summary>
    /// <param name="name">The name.</param>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(" nightly")]
    [InlineData("nightly ")]
    [InlineData("café")]
    [InlineData("line\nbreak")]
    public async Task Create_NameThatCannotBeKept_IsRefusedAndSendsNothing(string name)
    {
        var instance = Harness.Cloud.AddInstance("web-0142");

        var result = await Harness.Provider.CreateSnapshotAsync(Take(instance, name), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.Empty(Harness.Cloud.Requests);
    }

    /// <summary>
    /// A name over the longest the plugin keeps is refused.
    /// </summary>
    [Fact]
    public async Task Create_NameOverTheLimit_IsRefused()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        var name = new string('a', VultrSnapshotDescriptions.MaxNameLength + 1);

        var result = await Harness.Provider.CreateSnapshotAsync(Take(instance, name), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.Empty(Harness.Cloud.Requests);
    }

    /// <summary>
    /// A suspended instance gets no snapshot.
    /// </summary>
    [Fact]
    public async Task Create_SuspendedInstance_IsRefusedWithAccessDenied()
    {
        var instance = Harness.Cloud.AddInstance("web-0142", "stopped");
        await Harness.MarkAsync(instance, VultrMark.Suspended);

        var result = await Harness.Provider.CreateSnapshotAsync(Take(instance, "nightly"), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
        Assert.Equal(0, Harness.Cloud.Count(HttpMethod.Post, "snapshots"));
    }

    /// <summary>
    /// An instance the platform does not hold is NotFound.
    /// </summary>
    [Fact]
    public async Task Create_UnknownInstance_IsNotFound()
    {
        var context = new VirtualServerRestorePointCreateContext(
            ProviderHarness.Server(),
            ProviderHarness.Service("00000000-0000-4000-8000-999999999999"),
            "nightly");

        var result = await Harness.Provider.CreateSnapshotAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
    }

    /// <summary>
    /// A snapshot in a state the plugin does not know is never taken for a finished one: the call is thrown.
    /// </summary>
    [Fact]
    public async Task Create_EarlierSnapshotWithAnUnknownStatus_Throws()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        AddSnapshot(instance, "nightly", "surprise");

        var thrown = await Assert.ThrowsAsync<VultrApiException>(
            () => Harness.Provider.CreateSnapshotAsync(Take(instance, "nightly"), CancellationToken.None));

        Assert.Equal(VultrApiFailureKind.Unexpected, thrown.Kind);
    }

    /// <summary>
    /// A rate limit on the snapshot call is thrown, never turned into an outcome.
    /// </summary>
    [Fact]
    public async Task Create_RateLimited_Throws()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        Harness.Cloud.Override = request => request.Path.EndsWith("/snapshots", StringComparison.Ordinal)
            ? FakeVultr.Error(HttpStatusCode.TooManyRequests)
            : null;

        var thrown = await Assert.ThrowsAsync<VultrApiException>(
            () => Harness.Provider.CreateSnapshotAsync(Take(instance, "nightly"), CancellationToken.None));

        Assert.Equal(VultrApiFailureKind.RateLimited, thrown.Kind);
    }

    /// <summary>
    /// A restore sends the id of the snapshot to the restore action of the instance, sets the restoring mark and
    /// answers Pending.
    /// </summary>
    [Fact]
    public async Task Restore_FinishedSnapshotOfTheInstance_SendsTheRestore()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        var snapshot = AddSnapshot(instance, "nightly");

        var result = await Harness.Provider.RestoreSnapshotAsync(On(instance, snapshot.Id), CancellationToken.None);

        var restore = Assert.Single(RestoreRequests());
        Assert.Equal(PanelOperationOutcome.Pending, result.Outcome);
        Assert.Equal($"/v2/instances/{instance.Id}/restore", restore.Path);
        Assert.Contains($"\"snapshot_id\":\"{snapshot.Id}\"", restore.Body, StringComparison.Ordinal);
        Assert.True(await Harness.IsMarkedAsync(instance, VultrMark.Restoring));
    }

    /// <summary>
    /// A repeat never sends the destructive restore again: it answers Pending while the instance is changing state,
    /// then Succeeded once it has settled, clears the mark, and only a new request restores again.
    /// </summary>
    [Fact]
    public async Task Restore_Repeated_SendsTheRestoreOnce()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        var snapshot = AddSnapshot(instance, "nightly");
        var first = await Harness.Provider.RestoreSnapshotAsync(On(instance, snapshot.Id), CancellationToken.None);
        instance.Status = "pending";

        var busy = await Harness.Provider.RestoreSnapshotAsync(On(instance, snapshot.Id), CancellationToken.None);
        instance.Status = "active";
        var done = await Harness.Provider.RestoreSnapshotAsync(On(instance, snapshot.Id), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Pending, first.Outcome);
        Assert.Equal(PanelOperationOutcome.Pending, busy.Outcome);
        Assert.Equal(PanelOperationOutcome.Succeeded, done.Outcome);
        Assert.Single(RestoreRequests());
        Assert.False(await Harness.IsMarkedAsync(instance, VultrMark.Restoring));

        await Harness.Provider.RestoreSnapshotAsync(On(instance, snapshot.Id), CancellationToken.None);
        Assert.Equal(2, RestoreRequests().Count);
    }

    /// <summary>
    /// A restore the platform refuses leaves no mark, so the next request is sent.
    /// </summary>
    [Fact]
    public async Task Restore_RefusedByThePlatform_LeavesNoMark()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        var snapshot = AddSnapshot(instance, "nightly");
        Harness.Cloud.Override = request => request.Path.EndsWith("/restore", StringComparison.Ordinal)
            ? FakeVultr.Error(HttpStatusCode.Forbidden)
            : null;

        var result = await Harness.Provider.RestoreSnapshotAsync(On(instance, snapshot.Id), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
        Assert.False(await Harness.IsMarkedAsync(instance, VultrMark.Restoring));
    }

    /// <summary>
    /// A restore whose call is thrown (outcome unknown) keeps the mark, so the repeat does not send it again.
    /// </summary>
    [Fact]
    public async Task Restore_CallThrown_KeepsTheMarkAndTheRepeatSendsNothing()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        var snapshot = AddSnapshot(instance, "nightly");
        Harness.Cloud.Override = request => request.Path.EndsWith("/restore", StringComparison.Ordinal)
            ? FakeVultr.Error(HttpStatusCode.InternalServerError)
            : null;
        await Assert.ThrowsAsync<VultrApiException>(
            () => Harness.Provider.RestoreSnapshotAsync(On(instance, snapshot.Id), CancellationToken.None));
        Harness.Cloud.Override = null;

        var repeat = await Harness.Provider.RestoreSnapshotAsync(On(instance, snapshot.Id), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, repeat.Outcome);
        Assert.Single(RestoreRequests());
    }

    /// <summary>
    /// A snapshot of another instance is not restored, and nothing is sent.
    /// </summary>
    [Fact]
    public async Task Restore_SnapshotOfAnotherInstance_IsNotFoundAndSendsNoRestore()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        var other = Harness.Cloud.AddInstance("web-0143");
        var foreign = AddSnapshot(other, "nightly");

        var result = await Harness.Provider.RestoreSnapshotAsync(On(instance, foreign.Id), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
        Assert.Empty(RestoreRequests());
    }

    /// <summary>
    /// A snapshot that is still being taken is not restored.
    /// </summary>
    [Fact]
    public async Task Restore_SnapshotStillBeingTaken_IsRefusedWithOther()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        var snapshot = AddSnapshot(instance, "nightly", "pending");

        var result = await Harness.Provider.RestoreSnapshotAsync(On(instance, snapshot.Id), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.Empty(RestoreRequests());
    }

    /// <summary>
    /// A suspended instance is not restored.
    /// </summary>
    [Fact]
    public async Task Restore_SuspendedInstance_IsRefusedWithAccessDenied()
    {
        var instance = Harness.Cloud.AddInstance("web-0142", "stopped");
        var snapshot = AddSnapshot(instance, "nightly");
        await Harness.MarkAsync(instance, VultrMark.Suspended);

        var result = await Harness.Provider.RestoreSnapshotAsync(On(instance, snapshot.Id), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
    }

    /// <summary>
    /// An instance that is changing state is thrown, so the host retries when it has settled.
    /// </summary>
    [Fact]
    public async Task Restore_InstanceChangingState_Throws()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        var snapshot = AddSnapshot(instance, "nightly");
        instance.Status = "pending";

        await Assert.ThrowsAsync<VultrApiException>(
            () => Harness.Provider.RestoreSnapshotAsync(On(instance, snapshot.Id), CancellationToken.None));
    }

    /// <summary>
    /// A delete removes the snapshot, and the repeats answer AlreadyApplied, never NotFound.
    /// </summary>
    [Fact]
    public async Task Delete_Repeated_DeletesOnce()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        var snapshot = AddSnapshot(instance, "nightly");

        var first = await VirtualServerContract.AssertDeleteSnapshotIsIdempotentAsync(
            Harness.Provider,
            On(instance, snapshot.Id),
            3,
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.Empty(Harness.Cloud.Snapshots);
        Assert.Equal(1, Harness.Cloud.Count(HttpMethod.Delete, $"snapshots/{snapshot.Id}"));
    }

    /// <summary>
    /// A service never deletes a snapshot of another instance or one taken by hand: it is answered AlreadyApplied and
    /// the snapshot stays.
    /// </summary>
    [Fact]
    public async Task Delete_SnapshotOfAnotherInstance_IsAlreadyAppliedAndStays()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        var other = Harness.Cloud.AddInstance("web-0143");
        var foreign = AddSnapshot(other, "nightly");

        var result = await Harness.Provider.DeleteSnapshotAsync(On(instance, foreign.Id), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Single(Harness.Cloud.Snapshots);
        Assert.Equal(0, Harness.Cloud.Count(HttpMethod.Delete, $"snapshots/{foreign.Id}"));
    }

    /// <summary>
    /// A snapshot that vanishes between the list and the delete is already gone.
    /// </summary>
    [Fact]
    public async Task Delete_SnapshotGoneAtTheDelete_IsAlreadyApplied()
    {
        var instance = Harness.Cloud.AddInstance("web-0142");
        var snapshot = AddSnapshot(instance, "nightly");
        Harness.Cloud.Override = request => request.Method == HttpMethod.Delete
            ? FakeVultr.Error(HttpStatusCode.NotFound)
            : null;

        var result = await Harness.Provider.DeleteSnapshotAsync(On(instance, snapshot.Id), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
    }

    /// <summary>
    /// A delete for an instance the platform does not hold is NotFound.
    /// </summary>
    [Fact]
    public async Task Delete_UnknownInstance_IsNotFound()
    {
        var context = new VirtualServerRestorePointContext(
            ProviderHarness.Server(),
            ProviderHarness.Service("00000000-0000-4000-8000-999999999999"),
            "snap-1");

        var result = await Harness.Provider.DeleteSnapshotAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
    }
}
