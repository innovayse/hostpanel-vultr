using System.Net;
using System.Text;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Vultr.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Vultr.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Vultr.Tests.Support;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Vultr.Tests.Application;

/// <summary>
/// The create: what is sent, how it is keyed on the label and the service tag, what is refused before anything is sent,
/// and how long it waits for the instance to come up.
/// </summary>
public sealed class VultrCreateTests
{
    /// <summary>
    /// A sample public key; synthetic.
    /// </summary>
    private const string SampleKey = "ssh-ed25519 AAAAC3NzaC1lZDI1NTE5AAAAISAMPLEKEYONLY owner@example.test";

    /// <summary>
    /// Gets the harness the test runs on.
    /// </summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>
    /// A create sends the label as label and host name, the region of the settings, the plan, the system and the tag of
    /// the service, keeps the paid backups off, and answers the addresses and the generated password.
    /// </summary>
    [Fact]
    public async Task Create_NewInstance_SendsLabelRegionPlanSystemAndServiceTag()
    {
        var result = await Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        var instance = Assert.Single(Harness.Cloud.Instances.Values);
        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal("web-0142", instance.Label);
        Assert.Equal("web-0142", instance.Hostname);
        Assert.Equal("ewr", instance.Region);
        Assert.Equal("vc2-1c-1gb", instance.Plan);
        Assert.Equal(215, instance.OsId);
        Assert.Equal("disabled", instance.Backups);
        Assert.Equal(new[] { "hostpanel-service-42" }, instance.Tags);
        Assert.Equal(ProviderHarness.Reference(instance), result.Value!.ProvisioningRef);
        Assert.Equal(instance.MainIp, result.Value.IpAddress);
        Assert.Equal(instance.V6MainIp, result.Value.Ipv6Address);
        Assert.Equal(FakeVultr.GeneratedPassword, result.Value.GeneratedPassword);
        Assert.False(result.Value.PasswordUnknown);
    }

    /// <summary>
    /// A location the host chose replaces the region of the settings, and the plan is looked up in that region.
    /// </summary>
    [Fact]
    public async Task Create_LocationChosenByTheHost_CreatesTheInstanceInThatRegion()
    {
        var context = ProviderHarness.Create() with { LocationId = "fra", Plan = new PanelPackage("vc2-1c-512mb") };

        var result = await Harness.Provider.CreateServerAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal("fra", Assert.Single(Harness.Cloud.Instances.Values).Region);
    }

    /// <summary>
    /// A location id that cannot be a region id is refused with <c>Other</c> before any request is sent.
    /// </summary>
    [Fact]
    public async Task Create_LocationThatIsNoRegionId_IsRefusedBeforeAnyRequest()
    {
        var context = ProviderHarness.Create() with { LocationId = "../instances" };

        var result = await Harness.Provider.CreateServerAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.Empty(Harness.Cloud.Requests);
    }

    /// <summary>
    /// A plan the chosen location does not offer is refused as unknown, and nothing is created.
    /// </summary>
    [Fact]
    public async Task Create_PlanNotOfferedInTheChosenLocation_IsPackageUnknown()
    {
        var context = ProviderHarness.Create() with { LocationId = "ewr", Plan = new PanelPackage("vc2-1c-512mb") };

        var result = await Harness.Provider.CreateServerAsync(context, CancellationToken.None);

        Assert.Equal(PanelRefusalReason.PackageUnknown, result.Reason);
        Assert.Empty(Harness.Cloud.Instances);
    }

    /// <summary>
    /// A create waits for the instance to come up, one pause for each read that still shows it being created.
    /// </summary>
    [Fact]
    public async Task Create_InstanceComesUpAfterSeveralReads_WaitsForIt()
    {
        Harness.Cloud.ActionPolls = 3;

        var result = await Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(3, Harness.Clock.Pauses);
        Assert.NotEqual("0.0.0.0", result.Value!.IpAddress);
    }

    /// <summary>
    /// An instance that is still being created when the wait ends is thrown, after three minutes on the clock, which is
    /// sixty pauses of three seconds.
    /// </summary>
    [Fact]
    public async Task Create_InstanceNeverComesUp_ThrowsAfterTheBoundedWait()
    {
        Harness.Cloud.ActionPolls = 1000;

        var thrown = await Assert.ThrowsAsync<VultrApiException>(
            () => Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None));

        Assert.Equal(VultrApiFailureKind.Unsettled, thrown.Kind);
        Assert.Equal(60, Harness.Clock.Pauses);
        Assert.Equal(TimeSpan.FromSeconds(180), Harness.Clock.Elapsed);
    }

    /// <summary>
    /// The retry of a create whose wait ran out finds the instance the first call made, and answers it with its
    /// reference and without a password: the password was returned once, by the call that is gone, and the answer says
    /// so by holding none. Nothing is created twice.
    /// </summary>
    [Fact]
    public async Task Create_RetryAfterTheWaitRanOut_FindsTheInstanceAndHasNoPasswordToHandBack()
    {
        Harness.Cloud.ActionPolls = 1000;
        await Assert.ThrowsAsync<VultrApiException>(
            () => Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None));
        var made = Harness.Cloud.Find("web-0142")!;

        var retry = await Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, retry.Outcome);
        Assert.Equal(ProviderHarness.Reference(made), retry.Value!.ProvisioningRef);
        Assert.Null(retry.Value.GeneratedPassword);
        Assert.True(retry.Value.PasswordUnknown);
        Assert.Equal(1, Harness.Cloud.Count(HttpMethod.Post, "instances"));
    }

    /// <summary>
    /// An earlier attempt that is still being created is thrown, not answered, so the host asks again when its address
    /// and state are final instead of treating an unfinished instance as done.
    /// </summary>
    /// <param name="status">The status of the earlier instance.</param>
    [Theory]
    [InlineData("pending")]
    [InlineData("resizing")]
    public async Task Create_EarlierAttemptStillBeingCreated_Throws(string status)
    {
        var earlier = Harness.Cloud.AddInstance("web-0142", serviceId: 42);
        earlier.Status = status;

        var thrown = await Assert.ThrowsAsync<VultrApiException>(
            () => Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None));

        Assert.Equal(VultrApiFailureKind.Unsettled, thrown.Kind);
        Assert.Equal(0, Harness.Cloud.Count(HttpMethod.Post, "instances"));
    }

    /// <summary>
    /// An earlier attempt that has come up and was stopped since is done: it is settled, so it is answered.
    /// </summary>
    [Fact]
    public async Task Create_EarlierAttemptThatIsSettledButStopped_IsAlreadyApplied()
    {
        var earlier = Harness.Cloud.AddInstance("web-0142", "stopped", serviceId: 42);

        var result = await Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal(ProviderHarness.Reference(earlier), result.Value!.ProvisioningRef);
    }

    /// <summary>
    /// A key is authorized for root through user data that is base64 text; without a key no user data is sent.
    /// </summary>
    [Fact]
    public async Task Create_WithAndWithoutAKey_SendsUserDataOnlyForAKey()
    {
        await Harness.Provider.CreateServerAsync(
            ProviderHarness.Create("with-key", sshKey: SampleKey),
            CancellationToken.None);
        await Harness.Provider.CreateServerAsync(ProviderHarness.Create("no-key"), CancellationToken.None);

        var withKey = Harness.Cloud.Find("with-key")!;
        var userData = Encoding.UTF8.GetString(Convert.FromBase64String(withKey.UserData!));
        Assert.Contains("name: root", userData, StringComparison.Ordinal);
        Assert.Contains(SampleKey, userData, StringComparison.Ordinal);
        Assert.Null(Harness.Cloud.Find("no-key")!.UserData);
    }

    /// <summary>
    /// The earlier attempt of the same service is found by label and tag, answered AlreadyApplied with its reference
    /// and no password, and nothing is created.
    /// </summary>
    [Fact]
    public async Task Create_EarlierAttemptOfTheSameService_IsAlreadyApplied()
    {
        var earlier = Harness.Cloud.AddInstance("web-0142", serviceId: 42);

        var result = await Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal(ProviderHarness.Reference(earlier), result.Value!.ProvisioningRef);
        Assert.Null(result.Value.GeneratedPassword);
        Assert.True(result.Value.PasswordUnknown);
        Assert.Equal(earlier.MainIp, result.Value.IpAddress);
        Assert.Equal(0, Harness.Cloud.Count(HttpMethod.Post, "instances"));
    }

    /// <summary>
    /// The label is looked up with the platform's label filter.
    /// </summary>
    [Fact]
    public async Task Create_LooksTheLabelUpWithTheFilter()
    {
        await Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        var lookup = Harness.Cloud.Requests.First(
            request => request.Method == HttpMethod.Get && request.Path == "/v2/instances");
        Assert.Equal("web-0142", lookup.Query["label"]);
    }

    /// <summary>
    /// An instance of another service, or one with no service tag, that holds the label makes the name unusable,
    /// because Vultr would otherwise create a second instance under the same label.
    /// </summary>
    /// <param name="serviceId">The service the stranger is tagged for, or <see langword="null"/> for none.</param>
    [Theory]
    [InlineData(7)]
    [InlineData(null)]
    public async Task Create_LabelHeldByAStranger_IsRefusedWithNameInvalid(int? serviceId)
    {
        Harness.Cloud.AddInstance("web-0142", serviceId: serviceId);

        var result = await Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.NameInvalid, result.Reason);
        Assert.Equal(0, Harness.Cloud.Count(HttpMethod.Post, "instances"));
    }

    /// <summary>
    /// When several instances hold the label, the one that carries the tag of the service is the earlier attempt.
    /// </summary>
    [Fact]
    public async Task Create_SeveralInstancesHoldTheLabel_PicksTheOneOfTheService()
    {
        Harness.Cloud.AddInstance("web-0142", serviceId: 7);
        var own = Harness.Cloud.AddInstance("web-0142", serviceId: 42);

        var result = await Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal(ProviderHarness.Reference(own), result.Value!.ProvisioningRef);
    }

    /// <summary>
    /// A name that is not a lower case host name is refused before any request is sent.
    /// </summary>
    [Fact]
    public async Task Create_InvalidName_IsRefusedWithNameInvalidAndSendsNothing()
    {
        var result = await Harness.Provider.CreateServerAsync(
            ProviderHarness.Create("Web_0142"),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.NameInvalid, result.Reason);
        Assert.Empty(Harness.Cloud.Requests);
    }

    /// <summary>
    /// A plan that is blank, unknown or not offered in the region of the settings is refused as unknown.
    /// </summary>
    /// <param name="plan">The plan id.</param>
    [Theory]
    [InlineData("")]
    [InlineData("vc2-9c-99gb")]
    [InlineData("vc2-1c-512mb")]
    [InlineData("vc2-2c-2gb")]
    public async Task Create_PlanThatCannotBeOrdered_IsRefusedWithPackageUnknown(string plan)
    {
        var result = await Harness.Provider.CreateServerAsync(
            ProviderHarness.Create(plan: plan),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.PackageUnknown, result.Reason);
        Assert.Equal(0, Harness.Cloud.Count(HttpMethod.Post, "instances"));
    }

    /// <summary>
    /// An image that is not a whole number, is not listed, or needs more than its id is refused as unknown.
    /// </summary>
    /// <param name="image">The image id.</param>
    [Theory]
    [InlineData("")]
    [InlineData("ubuntu")]
    [InlineData("2 15")]
    [InlineData("999")]
    [InlineData("159")]
    [InlineData("164")]
    public async Task Create_ImageThatCannotBeInstalled_IsRefusedWithImageUnknown(string image)
    {
        var result = await Harness.Provider.CreateServerAsync(
            ProviderHarness.Create(image: image),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.ImageUnknown, result.Reason);
        Assert.Equal(0, Harness.Cloud.Count(HttpMethod.Post, "instances"));
    }

    /// <summary>
    /// A key that is not one OpenSSH key is refused before any request is sent.
    /// </summary>
    [Fact]
    public async Task Create_KeyThatIsNotAnOpenSshKey_IsRefusedAndSendsNothing()
    {
        var result = await Harness.Provider.CreateServerAsync(
            ProviderHarness.Create(sshKey: "ssh-rsa AAAA\nruncmd: [reboot]"),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.Empty(Harness.Cloud.Requests);
    }

    /// <summary>
    /// A region setting that is missing, blank or not a region id is refused before any request is sent.
    /// </summary>
    /// <param name="region">The value of the setting, or <see langword="null"/> for none.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    [InlineData("EWR")]
    [InlineData("ewr/../x")]
    public async Task Create_RegionSettingUnusable_IsRefusedAndSendsNothing(string? region)
    {
        var harness = new ProviderHarness(region);

        var result = await harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.Empty(harness.Cloud.Requests);
    }

    /// <summary>
    /// A region setting with spaces around it is read without them.
    /// </summary>
    [Fact]
    public async Task Create_RegionSettingWithSpaces_IsTrimmed()
    {
        var harness = new ProviderHarness("  fra ");

        var result = await harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal("fra", harness.Cloud.Find("web-0142")!.Region);
    }

    /// <summary>
    /// A refusal of the create call that is not a clear refusal, a bad request, is thrown, so the host retries.
    /// </summary>
    [Fact]
    public async Task Create_PlatformAnswersBadRequest_Throws()
    {
        Harness.Cloud.Override = request => request.Method == HttpMethod.Post && request.Path == "/v2/instances"
            ? FakeVultr.Error(HttpStatusCode.BadRequest, "Server add failed: account limit reached")
            : null;

        await Assert.ThrowsAsync<VultrApiException>(
            () => Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None));
    }

    /// <summary>
    /// A create the platform refuses because the account is at its instance limit or the plan has no capacity answers
    /// HTTP 400 with the documented error body (<c>{"error": "...", "status": 400}</c>, see
    /// https://www.vultr.com/api/#section/Introduction/Errors). The body carries no machine-readable code, and the plugin
    /// never reads the message, so the answer is not mapped to <c>LimitReached</c>: it is thrown, nothing is created and no
    /// text of the platform reaches the exception or the log.
    /// </summary>
    /// <param name="message">A message in the style of the platform's limit and capacity refusals.</param>
    [Theory]
    [InlineData("Server add failed: You have reached your instance limit.")]
    [InlineData("Unable to create instance: the plan is out of stock in this region.")]
    public async Task Create_QuotaOrCapacityRefusal_IsThrownAndLeavesNothingBehind(string message)
    {
        Harness.Cloud.Override = request => request.Method == HttpMethod.Post && request.Path == "/v2/instances"
            ? FakeVultr.Error(HttpStatusCode.BadRequest, message)
            : null;

        var thrown = await Assert.ThrowsAsync<VultrApiException>(
            () => Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None));

        Assert.Equal(VultrApiFailureKind.Unexpected, thrown.Kind);
        Assert.DoesNotContain(message, thrown.Message, StringComparison.Ordinal);
        Assert.Empty(Harness.Cloud.Instances);
        Assert.DoesNotContain(Harness.Log.Entries, entry => entry.Text.Contains(message, StringComparison.Ordinal));
    }

    /// <summary>
    /// A successful create is logged once, with the service id and nothing else about the instance.
    /// </summary>
    [Fact]
    public async Task Create_Success_LogsTheServiceIdOnly()
    {
        await Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        var line = Assert.Single(Harness.Log.Entries, entry => entry.Level == LogLevel.Information);
        Assert.Equal("Vultr instance created for service 42.", line.Text);
    }

    /// <summary>
    /// The product options switch the paid backups on and the IPv6 address off, and are sent as the platform's words.
    /// </summary>
    [Fact]
    public async Task Create_WithProductOptions_SendsBackupsAndIpv6AsChosen()
    {
        var options = new Dictionary<string, string> { ["backups"] = "enabled", ["enableIpv6"] = "false" };

        var result = await Harness.Provider.CreateServerAsync(
            ProviderHarness.Create(options: options),
            CancellationToken.None);

        var instance = Assert.Single(Harness.Cloud.Instances.Values);
        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal("enabled", instance.Backups);
        Assert.False(instance.EnableIpv6);
    }

    /// <summary>
    /// Without the options a create keeps the paid backups off and asks for an IPv6 address, as before.
    /// </summary>
    [Fact]
    public async Task Create_WithoutProductOptions_KeepsBackupsOffAndAsksForIpv6()
    {
        await Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        var instance = Assert.Single(Harness.Cloud.Instances.Values);
        Assert.Equal("disabled", instance.Backups);
        Assert.True(instance.EnableIpv6);
    }

    /// <summary>
    /// A value that is not one of the words is refused with Other before any request is sent.
    /// </summary>
    /// <param name="key">The option.</param>
    /// <param name="value">The value.</param>
    [Theory]
    [InlineData("backups", "yes")]
    [InlineData("backups", "Enabled")]
    [InlineData("enableIpv6", "1")]
    [InlineData("enableIpv6", "")]
    public async Task Create_ProductOptionWithAnUnknownValue_IsRefusedAndSendsNothing(string key, string value)
    {
        var options = new Dictionary<string, string> { [key] = value };

        var result = await Harness.Provider.CreateServerAsync(
            ProviderHarness.Create(options: options),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.Empty(Harness.Cloud.Requests);
    }

    /// <summary>
    /// An option the plugin does not know is ignored.
    /// </summary>
    [Fact]
    public async Task Create_UnknownProductOption_IsIgnored()
    {
        var options = new Dictionary<string, string> { ["colour"] = "blue" };

        var result = await Harness.Provider.CreateServerAsync(
            ProviderHarness.Create(options: options),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
    }
}
