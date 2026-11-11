using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Innovayse.Hostpanel.Plugins.Vultr.Domain;
using Innovayse.Hostpanel.Plugins.Vultr.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Vultr.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Vultr.Infrastructure.Dtos;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Vultr.Infrastructure;

/// <summary>
/// Sends one call on the client the host's transport provides and reads its answer, within the limits of
/// <see cref="VultrLimits"/>. A success is the JSON the caller asked for. An error answer is decided from its HTTP
/// status and the status its body repeats alone (<see cref="VultrErrors.Classify"/>): a clear, final refusal comes
/// back as a failure, everything else (a rate limit, a server error, any other client error, a body that is not the
/// platform's JSON, an answer that is too large or too slow) is thrown. It logs the label of the call and the HTTP
/// status, and nothing the platform said.
/// </summary>
internal sealed class VultrSender
{
    /// <summary>
    /// The media type the plugin asks the platform to answer in and sends.
    /// </summary>
    private const string JsonMediaType = "application/json";

    /// <summary>
    /// The size of the pieces an answer is read in, in bytes.
    /// </summary>
    private const int ChunkBytes = 16 * 1024;

    /// <summary>
    /// How the plugin reads and writes JSON; the wire names are pinned on the Wire records.
    /// </summary>
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// The client from the host's transport; the host owns its connection pool.
    /// </summary>
    private readonly HttpClient _http;

    /// <summary>
    /// Where the API answers and the key the requests are signed with.
    /// </summary>
    private readonly VultrEndpoint _endpoint;

    /// <summary>
    /// Structured logger; it never receives the key, a label or the platform's text.
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>
    /// How much of an answer is read and for how long.
    /// </summary>
    private readonly VultrLimits _limits;

    /// <summary>
    /// Initializes the sender.
    /// </summary>
    /// <param name="http">The client created by the host's transport for this operation.</param>
    /// <param name="endpoint">Where the API answers and the key to sign with.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="limits">How much of an answer is read and for how long.</param>
    public VultrSender(HttpClient http, VultrEndpoint endpoint, ILogger logger, VultrLimits limits)
    {
        _http = http;
        _endpoint = endpoint;
        _logger = logger;
        _limits = limits;
    }

    /// <summary>
    /// Sends a call whose answer carries nothing the caller needs.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or a clear, final refusal.</returns>
    /// <exception cref="VultrApiException">The platform answered something that leaves the outcome unknown.</exception>
    public async Task<VultrResult> SendAsync(VultrCall call, CancellationToken ct)
    {
        var exchange = await ExchangeAsync(call, ct);
        return exchange.Failure is { } failure ? VultrResult.Fail(failure) : VultrResult.Accept();
    }

    /// <summary>
    /// Sends a call and reads the JSON it answers.
    /// </summary>
    /// <typeparam name="TWire">The shape of the answer.</typeparam>
    /// <param name="call">The call.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The answer, or a clear, final refusal.</returns>
    /// <exception cref="VultrApiException">The platform answered something that leaves the outcome unknown.</exception>
    public async Task<VultrResult<TWire>> SendAsync<TWire>(VultrCall call, CancellationToken ct)
        where TWire : class
    {
        var exchange = await ExchangeAsync(call, ct);
        return exchange.Failure is { } failure
            ? VultrResult<TWire>.Fail(failure)
            : VultrResult<TWire>.Accept(Read<TWire>(call, exchange.Value));
    }

    /// <summary>
    /// Reads the status the body of an error answer repeats.
    /// </summary>
    /// <param name="text">The body, which may be anything: a proxy can answer in its own words.</param>
    /// <returns>The status, or <see langword="null"/> when the body is not the platform's error shape.</returns>
    private static int? ReadErrorStatus(string text)
    {
        try
        {
            return JsonSerializer.Deserialize<VultrErrorWire>(text, Json)?.Status;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// Reads the JSON of a successful answer.
    /// </summary>
    /// <typeparam name="TWire">The shape of the answer.</typeparam>
    /// <param name="call">The call it answers.</param>
    /// <param name="reply">The answer.</param>
    /// <returns>The deserialized answer.</returns>
    /// <exception cref="VultrApiException">The body is not the expected JSON.</exception>
    private static TWire Read<TWire>(VultrCall call, VultrReply reply)
        where TWire : class
    {
        try
        {
            return JsonSerializer.Deserialize<TWire>(reply.Text, Json)
                ?? throw new VultrApiException(call.Operation, reply.Status, "the answer is empty");
        }
        catch (JsonException)
        {
            throw new VultrApiException(call.Operation, reply.Status, "the answer is not the expected JSON");
        }
    }

    /// <summary>
    /// Sends a call and reads the whole answer within the limits.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The answer of a success, or a clear, final refusal.</returns>
    /// <exception cref="VultrApiException">
    /// The answer is not a clear refusal, is too large, or is not complete within the deadline.
    /// </exception>
    private async Task<VultrResult<VultrReply>> ExchangeAsync(VultrCall call, CancellationToken ct)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(_limits.Deadline);
        try
        {
            using var message = BuildMessage(call);
            using var response = await _http.SendAsync(
                message,
                HttpCompletionOption.ResponseHeadersRead,
                deadline.Token);
            var text = await ReadBoundedAsync(call, response, deadline.Token);
            if (response.IsSuccessStatusCode)
            {
                return VultrResult<VultrReply>.Accept(new VultrReply(response.StatusCode, text));
            }

            if (VultrErrors.Classify(response.StatusCode, ReadErrorStatus(text)) is { } failure)
            {
                _logger.LogWarning(
                    "Vultr {Operation} was refused (HTTP {Status}).",
                    call.Operation,
                    (int)response.StatusCode);
                return VultrResult<VultrReply>.Fail(failure);
            }

            throw new VultrApiException(call.Operation, response.StatusCode, "unexpected answer");
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested && deadline.IsCancellationRequested)
        {
            throw new VultrApiException(call.Operation, "the platform did not answer within the deadline");
        }
    }

    /// <summary>
    /// Builds the request of a call, signed with the key.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <returns>The request.</returns>
    private HttpRequestMessage BuildMessage(VultrCall call)
    {
        var message = new HttpRequestMessage(call.Method, _endpoint.Resolve(call.Path, call.Query));
        message.Headers.Authorization = _endpoint.Authorization();
        message.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(JsonMediaType));
        if (call.Body is { } body)
        {
            message.Content = JsonContent.Create(body, body.GetType(), null, Json);
        }

        return message;
    }

    /// <summary>
    /// Reads the body of an answer, at most <see cref="VultrLimits.MaxBodyBytes"/> bytes.
    /// </summary>
    /// <param name="call">The call it answers.</param>
    /// <param name="response">The answer, whose headers have been read.</param>
    /// <param name="ct">Cancellation token; it carries the deadline.</param>
    /// <returns>The body as text.</returns>
    /// <exception cref="VultrApiException">The body is larger than the limit.</exception>
    private async Task<string> ReadBoundedAsync(VultrCall call, HttpResponseMessage response, CancellationToken ct)
    {
        if (response.Content.Headers.ContentLength > _limits.MaxBodyBytes)
        {
            throw TooLarge(call, response.StatusCode);
        }

        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var buffer = new MemoryStream();
        var chunk = new byte[ChunkBytes];
        var read = await stream.ReadAsync(chunk, ct);
        while (read > 0)
        {
            if (buffer.Length + read > _limits.MaxBodyBytes)
            {
                throw TooLarge(call, response.StatusCode);
            }

            buffer.Write(chunk, 0, read);
            read = await stream.ReadAsync(chunk, ct);
        }

        return Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
    }

    /// <summary>
    /// Builds the exception for an answer that is larger than the limit.
    /// </summary>
    /// <param name="call">The call it answers.</param>
    /// <param name="status">The HTTP status of the answer.</param>
    /// <returns>The exception.</returns>
    private static VultrApiException TooLarge(VultrCall call, HttpStatusCode status)
    {
        return new VultrApiException(call.Operation, status, "the answer is larger than the plugin reads");
    }
}
