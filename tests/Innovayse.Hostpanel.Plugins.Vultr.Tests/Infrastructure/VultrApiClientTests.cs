using System.Net;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Http;
using Innovayse.Hostpanel.Plugins.Vultr.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Vultr.Domain;
using Innovayse.Hostpanel.Plugins.Vultr.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Vultr.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Vultr.Infrastructure;
using Innovayse.Hostpanel.Plugins.Vultr.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Vultr.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Vultr.Tests.Infrastructure;

/// <summary>
/// The API client on its own: the addresses and headers it sends, how it follows pages, what it reads of an answer and
/// for how long, what it makes of a fault, and how it waits for a state.
/// </summary>
public sealed class VultrApiClientTests
{
    /// <summary>
    /// A fault message that names the host and the port, as the message of a real transport fault does; the marker lets
    /// a test prove that no part of it is kept.
    /// </summary>
    private const string FaultMessage = "marker-7731: connection refused by api.vultr.com:443";

    /// <summary>
    /// The id of an instance in an answer that is well formed.
    /// </summary>
    private const string InstanceId = "5b3a7f2e-11c4-4d0e-9a8b-6f1d2c3e4a5b";

    /// <summary>
    /// Gets the fake platform the client talks to.
    /// </summary>
    private FakeVultr Cloud { get; } = new();

    /// <summary>
    /// Gets the clock whose pauses take no time.
    /// </summary>
    private SteppingClock Clock { get; } = new(ProviderHarness.Now);

    /// <summary>
    /// Gets the logger the client writes to.
    /// </summary>
    private RecordingLogger<VultrApiClientTests> Log { get; } = new();

    /// <summary>
    /// Builds a list answer with a next cursor.
    /// </summary>
    /// <param name="key">The name of the list member.</param>
    /// <param name="next">The cursor of the next page.</param>
    /// <returns>The answer.</returns>
    private static HttpResponseMessage PageWithNext(string key, string next)
    {
        return FakeVultr.Json(
            HttpStatusCode.OK,
            new Dictionary<string, object?>
            {
                [key] = new List<object>(),
                ["meta"] = new Dictionary<string, object?>
                {
                    ["total"] = 0,
                    ["links"] = new Dictionary<string, object?> { ["next"] = next },
                },
            });
    }

    /// <summary>
    /// Builds a transport fault whose message and inner exception name the host and the port.
    /// </summary>
    /// <param name="kind">The kind of fault: <c>request</c>, <c>io</c> or <c>httpio</c>.</param>
    /// <returns>The fault.</returns>
    private static Exception TransportFault(string kind)
    {
        return kind switch
        {
            "request" => new HttpRequestException(FaultMessage, new IOException(FaultMessage)),
            "io" => new IOException(FaultMessage),
            _ => new HttpIOException(HttpRequestError.ResponseEnded, FaultMessage),
        };
    }

    /// <summary>
    /// Builds an answer with a body of text.
    /// </summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="body">The body.</param>
    /// <returns>The answer.</returns>
    private static HttpResponseMessage Text(HttpStatusCode status, string body)
    {
        return new HttpResponseMessage(status) { Content = new StringContent(body) };
    }

    /// <summary>
    /// Builds a client over the fake platform.
    /// </summary>
    /// <param name="limits">The limits of the client, or <see langword="null"/> for the defaults.</param>
    /// <returns>The client.</returns>
    private IVultrApi Client(VultrLimits? limits = null)
    {
        var endpoint = VultrEndpoint.TryCreate(ProviderHarness.Server())!;
        return new VultrApiClient(
            new HttpClient(Cloud, disposeHandler: false),
            endpoint,
            Clock,
            Log,
            limits ?? VultrLimits.Default);
    }

    /// <summary>
    /// A read is a GET over HTTPS to the version segment and the instance path, signed with the key in the
    /// authorization header only, and the key is in no address and no body.
    /// </summary>
    [Fact]
    public async Task GetInstance_SendsAGetWithTheKeyInTheHeaderOnly()
    {
        var instance = Cloud.AddInstance("web-0142");

        var result = await Client().GetInstanceAsync(instance.Id, CancellationToken.None);

        var request = Assert.Single(Cloud.Requests);
        Assert.Equal(instance.Id, result.Value.Id);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal("https", request.Scheme);
        Assert.Equal(ProviderHarness.Host, request.Host);
        Assert.Equal(443, request.Port);
        Assert.Equal($"/v2/instances/{instance.Id}", request.Path);
        Assert.Equal("Bearer " + FakeVultr.Key, request.Authorization);
        Assert.DoesNotContain(FakeVultr.Key, request.Path + request.RawQuery + request.Body, StringComparison.Ordinal);
    }

    /// <summary>
    /// The traffic is read from the bandwidth address of the instance and only the outbound bytes of each day are
    /// kept.
    /// </summary>
    [Fact]
    public async Task GetBandwidth_ReadsTheOutboundBytesOfEachDay()
    {
        var instance = Cloud.AddInstance("web-0142");
        instance.OutgoingBytesByDay["2026-11-01"] = 40;
        instance.OutgoingBytesByDay["2026-11-02"] = 2;

        var result = await Client().GetBandwidthAsync(instance.Id, CancellationToken.None);

        var request = Assert.Single(Cloud.Requests);
        Assert.Null(result.Failure);
        Assert.Equal($"/v2/instances/{instance.Id}/bandwidth", request.Path);
        Assert.Equal(40L, result.Value.OutgoingBytesByDay[new DateOnly(2026, 11, 1)]);
        Assert.Equal(2L, result.Value.OutgoingBytesByDay[new DateOnly(2026, 11, 2)]);
    }

    /// <summary>
    /// A day the plugin cannot read, a key that is no date or a missing or negative count, is left out.
    /// </summary>
    [Fact]
    public async Task GetBandwidth_UnreadableDays_AreLeftOut()
    {
        var instance = Cloud.AddInstance("web-0142");
        Cloud.Override = _ => FakeVultr.Json(
            HttpStatusCode.OK,
            new Dictionary<string, object?>
            {
                ["bandwidth"] = new Dictionary<string, object?>
                {
                    ["2026-11-01"] = new Dictionary<string, object?> { ["outgoing_bytes"] = 5L },
                    ["yesterday"] = new Dictionary<string, object?> { ["outgoing_bytes"] = 6L },
                    ["2026-11-02"] = new Dictionary<string, object?> { ["outgoing_bytes"] = -1L },
                    ["2026-11-03"] = new Dictionary<string, object?>(),
                    ["2026-11-04"] = null,
                },
            });

        var result = await Client().GetBandwidthAsync(instance.Id, CancellationToken.None);

        Assert.Null(result.Failure);
        var day = Assert.Single(result.Value.OutgoingBytesByDay);
        Assert.Equal(new DateOnly(2026, 11, 1), day.Key);
        Assert.Equal(5L, day.Value);
    }

    /// <summary>
    /// An instance the account does not hold is a not found result.
    /// </summary>
    [Fact]
    public async Task GetBandwidth_UnknownInstance_IsNotFound()
    {
        var result = await Client().GetBandwidthAsync(Guid.NewGuid(), CancellationToken.None);

        Assert.Equal(VultrFailure.NotFound, result.Failure);
    }

    /// <summary>
    /// A create sends the typed body with the platform's member names: the label as label and host name, the tag of the
    /// service, the paid backups off, IPv6 on, and no user data without a key.
    /// </summary>
    [Fact]
    public async Task CreateInstance_SendsTheWireMembersByTheirNames()
    {
        var instance = new VultrNewInstance("web-0142", "ewr", "vc2-1c-1gb", 215, 42, null);

        var result = await Client().CreateInstanceAsync(instance, CancellationToken.None);

        using var body = JsonDocument.Parse(Assert.Single(Cloud.Requests, request => request.Body.Length > 0).Body);
        var root = body.RootElement;
        Assert.Null(result.Failure);
        Assert.Equal("ewr", root.GetProperty("region").GetString());
        Assert.Equal("vc2-1c-1gb", root.GetProperty("plan").GetString());
        Assert.Equal("web-0142", root.GetProperty("label").GetString());
        Assert.Equal("web-0142", root.GetProperty("hostname").GetString());
        Assert.Equal(215, root.GetProperty("os_id").GetInt32());
        Assert.Equal("hostpanel-service-42", root.GetProperty("tags")[0].GetString());
        Assert.Equal("disabled", root.GetProperty("backups").GetString());
        Assert.True(root.GetProperty("enable_ipv6").GetBoolean());
        Assert.False(root.TryGetProperty("user_data", out _));
    }

    /// <summary>
    /// Only the instances whose label equals the one asked for are answered, even when the platform ignores the filter.
    /// </summary>
    [Fact]
    public async Task FindInstancesByLabel_PlatformIgnoresTheFilter_KeepsExactLabelsOnly()
    {
        Cloud.IgnoreLabelFilter = true;
        Cloud.AddInstance("web-0142");
        Cloud.AddInstance("web-0142-old");
        Cloud.AddInstance("web-01420");
        Cloud.AddInstance("web-0142");

        var result = await Client().FindInstancesByLabelAsync("web-0142", CancellationToken.None);

        Assert.Equal(2, result.Value.Count);
        Assert.All(result.Value, instance => Assert.Equal("web-0142", instance.Label));
    }

    /// <summary>
    /// A label with characters of a query is sent escaped and arrives whole.
    /// </summary>
    [Fact]
    public async Task FindInstancesByLabel_LabelWithQueryCharacters_IsEscaped()
    {
        await Client().FindInstancesByLabelAsync("a b&c=d", CancellationToken.None);

        var request = Assert.Single(Cloud.Requests);
        Assert.Contains("label=a%20b%26c%3Dd", request.RawQuery, StringComparison.Ordinal);
        Assert.Equal("a b&c=d", request.Query["label"]);
        Assert.Equal("100", request.Query["per_page"]);
    }

    /// <summary>
    /// The first page of a listing sends no cursor, and the next page sends the cursor the platform handed out.
    /// </summary>
    [Fact]
    public async Task ListInstances_NextPage_SendsTheCursorTheCloudHandedOut()
    {
        Cloud.PageLimit = 1;
        Cloud.AddInstance("web-0142");
        Cloud.AddInstance("web-0143");

        var first = await Client().ListInstancesAsync(null, CancellationToken.None);
        var second = await Client().ListInstancesAsync(first.Value.NextCursor, CancellationToken.None);

        Assert.False(Cloud.Requests[0].Query.ContainsKey("cursor"));
        Assert.Equal("cur1", Cloud.Requests[1].Query["cursor"]);
        Assert.Equal(2, first.Value.Total);
        Assert.Null(second.Value.NextCursor);
    }

    /// <summary>
    /// A next cursor the plugin could not send back, because it is too long or holds other characters, is not handed
    /// on: the page is thrown, so the next request is never built from it.
    /// </summary>
    /// <param name="cursor">The cursor the platform hands out.</param>
    [Theory]
    [InlineData("a&per_page=500")]
    [InlineData("../instances")]
    public async Task ListInstances_NextCursorTheClientCannotSendBack_Throws(string cursor)
    {
        Cloud.Override = _ => PageWithNext("instances", cursor);

        var thrown = await Assert.ThrowsAsync<VultrApiException>(
            () => Client().ListInstancesAsync(null, CancellationToken.None));

        Assert.Equal(VultrApiFailureKind.Unexpected, thrown.Kind);
    }

    /// <summary>
    /// A next cursor that is longer than a cursor may be is not handed on either.
    /// </summary>
    [Fact]
    public async Task ListInstances_NextCursorThatIsTooLong_Throws()
    {
        Cloud.Override = _ => PageWithNext("instances", new string('a', VultrPaging.MaxCursorLength + 1));

        await Assert.ThrowsAsync<VultrApiException>(() => Client().ListInstancesAsync(null, CancellationToken.None));
    }

    /// <summary>
    /// A list whose next cursor never moves forward is not followed for ever: the client throws.
    /// </summary>
    [Fact]
    public async Task ListPlans_CursorThatDoesNotMoveForward_Throws()
    {
        Cloud.Override = _ => PageWithNext("plans", "same");

        await Assert.ThrowsAsync<VultrApiException>(() => Client().ListPlansAsync("ewr", CancellationToken.None));

        Assert.Equal(2, Cloud.Requests.Count);
    }

    /// <summary>
    /// A list that goes on with new cursors for ever is given up after the most pages the client follows.
    /// </summary>
    [Fact]
    public async Task ListImages_ListThatNeverEnds_ThrowsAfterTheMostPages()
    {
        var page = 0;
        Cloud.Override = _ => PageWithNext("os", "cursor" + page++);

        await Assert.ThrowsAsync<VultrApiException>(() => Client().ListImagesAsync(CancellationToken.None));

        Assert.Equal(VultrPaging.MaxPages, Cloud.Requests.Count);
    }

    /// <summary>
    /// A plan that names no region is offered in none, and a plan that names regions is offered in those only.
    /// </summary>
    [Fact]
    public async Task ListPlans_PlanThatNamesNoRegion_IsNotOffered()
    {
        var ewr = await Client().ListPlansAsync("ewr", CancellationToken.None);
        var fra = await Client().ListPlansAsync("fra", CancellationToken.None);

        Assert.DoesNotContain(ewr.Value, plan => plan.Name == "vc2-2c-2gb");
        Assert.DoesNotContain(fra.Value, plan => plan.Name == "vc2-2c-2gb");
        Assert.Contains(ewr.Value, plan => plan.Name == "vc2-1c-1gb");
        Assert.DoesNotContain(ewr.Value, plan => plan.Name == "vc2-1c-512mb");
    }

    /// <summary>
    /// An answer that is not JSON, empty, or of another shape is thrown, and the message names the call and the status
    /// only.
    /// </summary>
    /// <param name="body">The body of the answer.</param>
    [Theory]
    [InlineData("<html>")]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("[]")]
    public async Task GetInstance_AnswerThatIsNotTheExpectedJson_Throws(string body)
    {
        Cloud.Override = _ => Text(HttpStatusCode.OK, body);

        var thrown = await Assert.ThrowsAsync<VultrApiException>(
            () => Client().GetInstanceAsync(Guid.NewGuid(), CancellationToken.None));

        Assert.Equal(VultrApiFailureKind.Unexpected, thrown.Kind);
        Assert.Matches(
            @"^Vultr get instance failed with HTTP 200: the answer is (empty|not the expected JSON)\.$",
            thrown.Message);
    }

    /// <summary>
    /// An answer that holds an instance without an id or a plan is not the platform's and is thrown, not guessed.
    /// </summary>
    /// <param name="instance">The instance member of the answer.</param>
    [Theory]
    [InlineData("{\"instance\":{\"label\":\"x\",\"plan\":\"vc2-1c-1gb\"}}")]
    [InlineData("{\"instance\":{\"id\":\"42\",\"plan\":\"vc2-1c-1gb\"}}")]
    [InlineData("{\"instance\":{\"id\":\"" + InstanceId + "\"}}")]
    [InlineData("{}")]
    public async Task GetInstance_InstanceWithoutIdOrPlan_Throws(string instance)
    {
        Cloud.Override = _ => Text(HttpStatusCode.OK, instance);

        await Assert.ThrowsAsync<VultrApiException>(
            () => Client().GetInstanceAsync(Guid.NewGuid(), CancellationToken.None));
    }

    /// <summary>
    /// A member name in another case is not the platform's member: the answer is read exactly, not leniently.
    /// </summary>
    [Fact]
    public async Task GetInstance_MemberNamesInOtherCase_AreNotRead()
    {
        Cloud.Override = _ => Text(
            HttpStatusCode.OK,
            "{\"Instance\":{\"Id\":\"" + InstanceId + "\",\"Plan\":\"vc2-1c-1gb\"}}");

        await Assert.ThrowsAsync<VultrApiException>(
            () => Client().GetInstanceAsync(Guid.NewGuid(), CancellationToken.None));
    }

    /// <summary>
    /// A number that arrives as text is not a number: the answer is read exactly, not leniently.
    /// </summary>
    [Fact]
    public async Task GetInstance_NumberInText_IsNotRead()
    {
        Cloud.Override = _ => Text(
            HttpStatusCode.OK,
            "{\"instance\":{\"id\":\"" + InstanceId + "\",\"plan\":\"vc2-1c-1gb\",\"os_id\":\"215\"}}");

        var thrown = await Assert.ThrowsAsync<VultrApiException>(
            () => Client().GetInstanceAsync(Guid.NewGuid(), CancellationToken.None));

        Assert.Contains("not the expected JSON", thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// The status an error body repeats must be a number in the member of that exact name, so a not found answer whose
    /// status is text, or whose member is spelled in another case, is not the platform's own and is never taken for an
    /// instance that is gone.
    /// </summary>
    /// <param name="body">The body of the not found answer.</param>
    [Theory]
    [InlineData("{\"error\":\"gone\",\"status\":\"404\"}")]
    [InlineData("{\"error\":\"gone\",\"Status\":404}")]
    public async Task DeleteInstance_NotFoundWhoseStatusIsNotReadExactly_IsNeverTakenForGone(string body)
    {
        var instance = Cloud.AddInstance("web-0142");
        Cloud.Override = request => request.Method == HttpMethod.Get ? Text(HttpStatusCode.NotFound, body) : null;

        await Assert.ThrowsAsync<VultrApiException>(
            () => Client().DeleteInstanceAsync(instance.Id, CancellationToken.None));
    }

    /// <summary>
    /// An answer that is larger than the limit, by its announced length, is thrown before it is read.
    /// </summary>
    [Fact]
    public async Task GetInstance_AnnouncedLengthAboveTheLimit_Throws()
    {
        Cloud.Override = _ => Text(HttpStatusCode.OK, new string('x', 2048));
        var client = Client(new VultrLimits(TimeSpan.FromSeconds(5), 1024));

        var thrown = await Assert.ThrowsAsync<VultrApiException>(
            () => client.GetInstanceAsync(Guid.NewGuid(), CancellationToken.None));

        Assert.Contains("larger", thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// An answer whose length is not announced and that never ends is cut off at the limit.
    /// </summary>
    [Fact]
    public async Task GetInstance_EndlessAnswer_IsCutOffAtTheLimit()
    {
        Cloud.Override = _ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new GeneratedContent(GeneratedBody.Endless),
        };
        var client = Client(new VultrLimits(TimeSpan.FromSeconds(30), 64 * 1024));

        var thrown = await Assert.ThrowsAsync<VultrApiException>(
            () => client.GetInstanceAsync(Guid.NewGuid(), CancellationToken.None));

        Assert.Contains("larger", thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// An error answer that is too large is thrown as well, not read to the end.
    /// </summary>
    [Fact]
    public async Task GetInstance_EndlessErrorAnswer_IsCutOffAtTheLimit()
    {
        Cloud.Override = _ => new HttpResponseMessage(HttpStatusCode.NotFound)
        {
            Content = new GeneratedContent(GeneratedBody.Endless),
        };
        var client = Client(new VultrLimits(TimeSpan.FromSeconds(30), 64 * 1024));

        var thrown = await Assert.ThrowsAsync<VultrApiException>(
            () => client.GetInstanceAsync(Guid.NewGuid(), CancellationToken.None));

        Assert.Contains("larger", thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// An answer whose body stops coming is given up when the clock reaches the deadline, and thrown.
    /// </summary>
    [Fact]
    public async Task GetInstance_BodyThatStalls_ThrowsWhenTheClockReachesTheDeadline()
    {
        Cloud.Override = _ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new GeneratedContent(GeneratedBody.Stalls),
        };
        var call = Client().GetInstanceAsync(Guid.NewGuid(), CancellationToken.None);

        Clock.Advance(VultrLimits.Default.Deadline);
        var thrown = await Assert.ThrowsAsync<VultrApiException>(() => call);

        Assert.Equal(VultrApiFailureKind.TimedOut, thrown.Kind);
        Assert.Contains("deadline", thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// A platform that never answers is given up when the clock reaches the deadline, and thrown. The deadline is
    /// measured on the clock the plugin was given, so the test waits for nothing.
    /// </summary>
    [Fact]
    public async Task GetInstance_PlatformThatNeverAnswers_ThrowsWhenTheClockReachesTheDeadline()
    {
        Cloud.Stalled = true;
        var call = Client().GetInstanceAsync(Guid.NewGuid(), CancellationToken.None);

        Clock.Advance(VultrLimits.Default.Deadline - TimeSpan.FromSeconds(1));
        Assert.False(call.IsCompleted);
        Clock.Advance(TimeSpan.FromSeconds(1));
        var thrown = await Assert.ThrowsAsync<VultrApiException>(() => call);

        Assert.Equal(VultrApiFailureKind.TimedOut, thrown.Kind);
        Assert.Contains("deadline", thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// A caller who gives up while the platform stalls gets the cancellation, not a platform fault.
    /// </summary>
    [Fact]
    public async Task GetInstance_CallerCancelsWhileThePlatformStalls_PropagatesTheCancellation()
    {
        Cloud.Stalled = true;
        using var cancelled = new CancellationTokenSource();
        var call = Client().GetInstanceAsync(Guid.NewGuid(), cancelled.Token);

        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => call);
    }

    /// <summary>
    /// A rate limit, a server error and any other client error that is not a clear refusal are thrown with the kind
    /// that tells them apart, and the message names the status.
    /// </summary>
    /// <param name="status">The HTTP status, repeated in the body as the platform does.</param>
    /// <param name="expected">The kind of failure.</param>
    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests, VultrApiFailureKind.RateLimited)]
    [InlineData(HttpStatusCode.InternalServerError, VultrApiFailureKind.ServerError)]
    [InlineData(HttpStatusCode.BadGateway, VultrApiFailureKind.ServerError)]
    [InlineData(HttpStatusCode.ServiceUnavailable, VultrApiFailureKind.ServerError)]
    [InlineData(HttpStatusCode.BadRequest, VultrApiFailureKind.Unexpected)]
    [InlineData(HttpStatusCode.Conflict, VultrApiFailureKind.Unexpected)]
    public async Task GetInstance_AnswerThatIsNotARefusal_ThrowsWithItsKind(
        HttpStatusCode status,
        VultrApiFailureKind expected)
    {
        Cloud.Override = _ => FakeVultr.Error(status);

        var thrown = await Assert.ThrowsAsync<VultrApiException>(
            () => Client().GetInstanceAsync(Guid.NewGuid(), CancellationToken.None));

        Assert.Equal(expected, thrown.Kind);
        Assert.Equal($"Vultr get instance failed with HTTP {(int)status}: unexpected answer.", thrown.Message);
    }

    /// <summary>
    /// A transport fault, whatever type it has, is thrown as the plugin's own exception of the unreachable kind, with
    /// no inner exception and nothing of the fault's text, so the host and the port it names appear nowhere.
    /// </summary>
    /// <param name="fault">The kind of fault.</param>
    [Theory]
    [InlineData("request")]
    [InlineData("io")]
    [InlineData("httpio")]
    public async Task GetInstance_TransportFault_IsUnreachableAndRevealsNothingOfTheFault(string fault)
    {
        Cloud.Override = _ => throw TransportFault(fault);

        var thrown = await Assert.ThrowsAsync<VultrApiException>(
            () => Client().GetInstanceAsync(Guid.NewGuid(), CancellationToken.None));

        Assert.Equal(VultrApiFailureKind.Unreachable, thrown.Kind);
        Assert.Null(thrown.InnerException);
        Assert.DoesNotContain("marker-7731", thrown.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("api.vultr.com", thrown.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    /// A connection that breaks while the body is read is the same unreachable fault.
    /// </summary>
    [Fact]
    public async Task GetInstance_ConnectionBreaksWhileTheBodyIsRead_IsUnreachable()
    {
        Cloud.Override = _ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new GeneratedContent(GeneratedBody.Breaks),
        };

        var thrown = await Assert.ThrowsAsync<VultrApiException>(
            () => Client().GetInstanceAsync(Guid.NewGuid(), CancellationToken.None));

        Assert.Equal(VultrApiFailureKind.Unreachable, thrown.Kind);
        Assert.Null(thrown.InnerException);
        Assert.DoesNotContain("api.vultr.com", thrown.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    /// A redirect the transport did not follow leaves the outcome unknown, whatever its status: it is thrown, never
    /// taken for an answer.
    /// </summary>
    /// <param name="status">The redirect status.</param>
    [Theory]
    [InlineData(HttpStatusCode.MovedPermanently)]
    [InlineData(HttpStatusCode.Found)]
    [InlineData(HttpStatusCode.TemporaryRedirect)]
    [InlineData(HttpStatusCode.PermanentRedirect)]
    public async Task GetInstance_RedirectThatWasNotFollowed_Throws(HttpStatusCode status)
    {
        Cloud.Override = _ =>
        {
            var redirect = new HttpResponseMessage(status);
            redirect.Headers.Location = new Uri("https://other.example.test/v2/instances");
            return redirect;
        };

        var thrown = await Assert.ThrowsAsync<VultrApiException>(
            () => Client().GetInstanceAsync(Guid.NewGuid(), CancellationToken.None));

        Assert.Equal(VultrApiFailureKind.Unexpected, thrown.Kind);
        Assert.Equal(
            $"Vultr get instance failed with HTTP {(int)status}: the platform answered with a redirect.",
            thrown.Message);
    }

    /// <summary>
    /// An answer that finally came from another host, because the transport followed a redirect, is not the platform's
    /// and is thrown, even when it looks like a good answer.
    /// </summary>
    /// <param name="address">The address the answer finally came from.</param>
    [Theory]
    [InlineData("https://other.example.test/v2/instances/x")]
    [InlineData("http://api.vultr.com/v2/instances/x")]
    [InlineData("https://api.vultr.com:8443/v2/instances/x")]
    public async Task GetInstance_AnswerThatCameFromAnotherAddress_Throws(string address)
    {
        Cloud.Override = _ =>
        {
            var answer = Text(
                HttpStatusCode.OK,
                "{\"instance\":{\"id\":\"" + InstanceId + "\",\"plan\":\"vc2-1c-1gb\"}}");
            answer.RequestMessage = new HttpRequestMessage(HttpMethod.Get, address);
            return answer;
        };

        var thrown = await Assert.ThrowsAsync<VultrApiException>(
            () => Client().GetInstanceAsync(Guid.NewGuid(), CancellationToken.None));

        Assert.Equal(VultrApiFailureKind.Unexpected, thrown.Kind);
        Assert.Contains("did not come from", thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// An instance that vanishes while the client waits for it is not taken for a change that happened: the call
    /// throws.
    /// </summary>
    [Fact]
    public async Task Start_InstanceVanishesWhileWaiting_Throws()
    {
        var instance = Cloud.AddInstance("web-0142", "stopped");
        var start = $"instances/{instance.Id}/start";
        Cloud.Override = request => request.Method == HttpMethod.Get && Cloud.Count(HttpMethod.Post, start) > 0
            ? FakeVultr.Error(HttpStatusCode.NotFound)
            : null;

        var thrown = await Assert.ThrowsAsync<VultrApiException>(
            () => Client().StartAsync(instance.Id, CancellationToken.None));

        Assert.Contains("could not be read while waiting", thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// A wait is bounded on the clock, not by the number of reads: reads that take twenty-five seconds each use the
    /// time up, so the wait gives up after four of them and three pauses instead of thirty.
    /// </summary>
    [Fact]
    public async Task Start_ReadsThatTakeLong_AreBoundedByTheTimeOnTheClock()
    {
        var instance = Cloud.AddInstance("web-0142", "stopped");
        Cloud.ActionPolls = 1000;
        Cloud.Override = request => request.Method == HttpMethod.Get
            ? SlowRead(TimeSpan.FromSeconds(25))
            : null;

        var thrown = await Assert.ThrowsAsync<VultrApiException>(
            () => Client().StartAsync(instance.Id, CancellationToken.None));

        Assert.Equal(VultrApiFailureKind.Unsettled, thrown.Kind);
        Assert.Equal(3, Clock.Pauses);
    }

    /// <summary>
    /// A reinstall is not over when the platform still shows the instance as it was, up and running: the wait goes on
    /// until the instance has been seen to change, and only then accepts it as up.
    /// </summary>
    [Fact]
    public async Task Reinstall_PlatformShowsTheOldStateFirst_WaitsUntilTheChangeHasBeenSeen()
    {
        var instance = Cloud.AddInstance("web-0142");
        Cloud.StaleReads = 2;

        var result = await Client().ReinstallAsync(instance.Id, CancellationToken.None);

        Assert.Null(result.Failure);
        Assert.Equal(FakeVultr.GeneratedPassword, result.Value.Value);
        Assert.Equal(3, Clock.Pauses);
        Assert.Equal(VultrPolling.Interval * 3, Clock.Elapsed);
    }

    /// <summary>
    /// A reinstall whose change the platform never shows is thrown after the bounded wait, as a reinstall that cannot
    /// be told from one that did not happen.
    /// </summary>
    [Fact]
    public async Task Reinstall_ChangeNeverShows_ThrowsAfterNinetySeconds()
    {
        var instance = Cloud.AddInstance("web-0142");
        Cloud.StaleReads = 1000;

        var thrown = await Assert.ThrowsAsync<VultrApiException>(
            () => Client().ReinstallAsync(instance.Id, CancellationToken.None));

        Assert.Equal(VultrApiFailureKind.Unsettled, thrown.Kind);
        Assert.Contains("did not show the change", thrown.Message, StringComparison.Ordinal);
        Assert.Equal(TimeSpan.FromSeconds(90), Clock.Elapsed);
    }

    /// <summary>
    /// A system change is not over when the platform still shows the old system, and it is over only when the new
    /// system is up.
    /// </summary>
    [Fact]
    public async Task ChangeSystem_PlatformShowsTheOldSystemFirst_WaitsForTheNewOne()
    {
        var instance = Cloud.AddInstance("web-0142");

        var result = await Client().ChangeSystemAsync(instance.Id, 477, CancellationToken.None);

        Assert.Null(result.Failure);
        Assert.Equal(477, instance.OsId);
        Assert.Equal(2, Clock.Pauses);
    }

    /// <summary>
    /// A not found answer whose body does not repeat the status is not the platform's own, so a delete never takes it
    /// for an instance that is gone.
    /// </summary>
    [Fact]
    public async Task DeleteInstance_NotFoundWithoutTheStatusInTheBody_IsNeverTakenForGone()
    {
        var instance = Cloud.AddInstance("web-0142");
        Cloud.Override = request => request.Method == HttpMethod.Get
            ? Text(HttpStatusCode.NotFound, "{\"error\":\"gone\"}")
            : null;

        await Assert.ThrowsAsync<VultrApiException>(
            () => Client().DeleteInstanceAsync(instance.Id, CancellationToken.None));
    }

    /// <summary>
    /// A refusal the client classifies is returned as a failure and logged as a warning with the call and the status.
    /// </summary>
    [Fact]
    public async Task GetInstance_UnknownInstance_IsAFailureAndLogsTheCallAndTheStatus()
    {
        var result = await Client().GetInstanceAsync(Guid.NewGuid(), CancellationToken.None);

        Assert.Equal(VultrFailure.NotFound, result.Failure);
        var warning = Assert.Single(Log.Entries);
        Assert.Equal("Vultr get instance was refused (HTTP 404).", warning.Text);
    }

    /// <summary>
    /// Lets a read take time on the clock and lets the fake answer it.
    /// </summary>
    /// <param name="taken">How long the read takes.</param>
    /// <returns><see langword="null"/>, so the fake answers.</returns>
    private HttpResponseMessage? SlowRead(TimeSpan taken)
    {
        Clock.Advance(taken);
        return null;
    }

    /// <summary>
    /// The plugin reads a 3xx answer as it is and never follows it, so it relies on a client that does not follow
    /// redirects; the SDK contract proves that the kind of client a host hands out returns the redirect untouched.
    /// </summary>
    /// <returns>A task that finishes when the check has run.</returns>
    [Fact]
    public async Task Transport_Client_DoesNotFollowARedirect()
    {
        await PluginHttpContract.AssertRedirectIsNotFollowedAsync(
            () => new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false }));
    }
}
