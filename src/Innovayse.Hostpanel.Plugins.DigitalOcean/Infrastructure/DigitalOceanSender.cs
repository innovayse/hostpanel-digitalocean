using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Http;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Enums;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Dtos;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure;

/// <summary>
/// Sends one call on the client the host's transport provides and reads its answer. The headers and the body of an
/// answer each have a deadline, and the body is read up to a limited number of bytes (see
/// <see cref="DigitalOceanRequestLimits"/>), both by <see cref="PluginHttp"/>. An answer must come from the address
/// the call was sent to, also after redirects. A success is the JSON the caller asked for, or exactly HTTP 204
/// for a call that carries no body. An error answer is decided from its HTTP status and its short id alone (see
/// <see cref="DigitalOceanErrors.Classify"/>): a clear, final refusal comes back as a failure, everything else (a rate
/// limit, a server error, a body that is not the platform's JSON, a call that is too slow, a platform that cannot be
/// reached) is thrown. It logs the label of the call and the HTTP status or the type of a transport fault, and nothing
/// the platform said.
/// </summary>
internal sealed class DigitalOceanSender
{
    /// <summary>
    /// The media type the plugin asks the platform to answer in and sends.
    /// </summary>
    private const string JsonMediaType = "application/json";

    /// <summary>
    /// The HTTP status of an answer that carries no body, the only success of a call that expects none.
    /// </summary>
    private const int NoContentStatus = (int)HttpStatusCode.NoContent;

    /// <summary>
    /// How the plugin reads and writes JSON: the plain defaults, so a member is matched by exactly the name pinned on
    /// the Wire record, case included.
    /// </summary>
    private static readonly JsonSerializerOptions Json = new();

    /// <summary>
    /// The client from the host's transport; the host owns its connection pool.
    /// </summary>
    private readonly HttpClient _client;

    /// <summary>
    /// Sends a request under a deadline and reads a body up to a limit.
    /// </summary>
    private readonly PluginHttp _http;

    /// <summary>
    /// Where the API answers and the token the requests are signed with.
    /// </summary>
    private readonly DigitalOceanEndpoint _endpoint;

    /// <summary>
    /// How large an answer may be and how long a call may take.
    /// </summary>
    private readonly DigitalOceanRequestLimits _limits;

    /// <summary>
    /// Structured logger; it never receives the token, a name or the platform's text.
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>
    /// Initializes the sender.
    /// </summary>
    /// <param name="http">The client created by the host's transport for this operation.</param>
    /// <param name="endpoint">Where the API answers and the token to sign with.</param>
    /// <param name="limits">How large an answer may be and how long a call may take.</param>
    /// <param name="time">The clock the deadline of a call is measured on.</param>
    /// <param name="logger">Structured logger.</param>
    public DigitalOceanSender(
        HttpClient http,
        DigitalOceanEndpoint endpoint,
        DigitalOceanRequestLimits limits,
        TimeProvider time,
        ILogger logger)
    {
        _client = http;
        _http = new PluginHttp(time);
        _endpoint = endpoint;
        _limits = limits;
        _logger = logger;
    }

    /// <summary>
    /// Sends a call and reads the JSON it answers.
    /// </summary>
    /// <typeparam name="TWire">The shape of the answer.</typeparam>
    /// <param name="call">The call.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The answer, or a clear, final refusal.</returns>
    /// <exception cref="DigitalOceanApiException">
    /// The platform answered something that leaves the outcome unknown.
    /// </exception>
    public async Task<DigitalOceanResult<TWire>> SendAsync<TWire>(DigitalOceanCall call, CancellationToken ct)
        where TWire : class
    {
        var answer = await ExchangeAsync(call, true, ct);
        return answer.Failure is { } failure
            ? DigitalOceanResult<TWire>.Fail(failure)
            : DigitalOceanResult<TWire>.Accept(Read<TWire>(call, answer));
    }

    /// <summary>
    /// Sends a call whose success carries no body, such as a delete. Only HTTP 204 is a success.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or a clear, final refusal.</returns>
    /// <exception cref="DigitalOceanApiException">
    /// The platform answered something that leaves the outcome unknown.
    /// </exception>
    public async Task<DigitalOceanResult> SendEmptyAsync(DigitalOceanCall call, CancellationToken ct)
    {
        var answer = await ExchangeAsync(call, false, ct);
        return answer.Failure is { } failure ? DigitalOceanResult.Fail(failure) : DigitalOceanResult.Accept();
    }

    /// <summary>
    /// Reads the JSON of a successful answer.
    /// </summary>
    /// <typeparam name="TWire">The shape of the answer.</typeparam>
    /// <param name="call">The call it answers.</param>
    /// <param name="answer">The successful answer.</param>
    /// <returns>The answer.</returns>
    /// <exception cref="DigitalOceanApiException">The body is not the expected JSON.</exception>
    private static TWire Read<TWire>(DigitalOceanCall call, DigitalOceanAnswer answer)
        where TWire : class
    {
        try
        {
            return JsonSerializer.Deserialize<TWire>(answer.Text, Json)
                ?? throw new DigitalOceanApiException(
                    DigitalOceanApiFailureKind.InvalidAnswer,
                    call.Operation,
                    answer.Status,
                    "the answer is empty");
        }
        catch (JsonException)
        {
            throw new DigitalOceanApiException(
                DigitalOceanApiFailureKind.InvalidAnswer,
                call.Operation,
                answer.Status,
                "the answer is not the expected JSON");
        }
    }

    /// <summary>
    /// Reads the short error id of an error answer.
    /// </summary>
    /// <param name="text">The body, which may be anything: a proxy can answer in its own words.</param>
    /// <returns>The id, or <see langword="null"/> when the body is not the platform's error shape.</returns>
    private static string? ReadErrorId(string text)
    {
        try
        {
            return JsonSerializer.Deserialize<DigitalOceanErrorWire>(text, Json)?.Id;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// Sends a call under its deadline and classifies the answer.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <param name="readBody">Whether the body of a success is read.</param>
    /// <param name="ct">The caller's cancellation token.</param>
    /// <returns>The success or the clear, final refusal.</returns>
    /// <exception cref="DigitalOceanApiException">
    /// The platform answered something that leaves the outcome unknown, did not answer in time, or could not be
    /// reached.
    /// </exception>
    private async Task<DigitalOceanAnswer> ExchangeAsync(DigitalOceanCall call, bool readBody, CancellationToken ct)
    {
        using var message = new HttpRequestMessage(call.Method, _endpoint.Resolve(call.Path, call.Query));
        message.Headers.Authorization = _endpoint.Authorization();
        message.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(JsonMediaType));
        if (call.Body is { } body)
        {
            message.Content = JsonContent.Create(body, body.GetType(), null, Json);
        }

        HttpResponseMessage response;
        try
        {
            response = await _http.SendAsync(_client, message, _limits.Timeout, ct);
        }
        catch (PluginHttpException exception)
        {
            throw Translate(call, null, exception);
        }

        using (response)
        {
            var status = (int)response.StatusCode;
            try
            {
                PluginHttp.EnsureFinalHost(response, _endpoint.BaseAddress);
                return await ClassifyAsync(call, response, status, readBody, ct);
            }
            catch (PluginHttpException exception)
            {
                throw Translate(call, status, exception);
            }
        }
    }

    /// <summary>
    /// Classifies an answer that came from the DigitalOcean address: a success, a clear and final refusal, or an
    /// outcome that is unknown.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <param name="response">The answer, whose headers have been read.</param>
    /// <param name="status">The HTTP status.</param>
    /// <param name="readBody">Whether the body of a success is read.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The success or the clear, final refusal.</returns>
    /// <exception cref="DigitalOceanApiException">
    /// The platform answered something that leaves the outcome unknown.
    /// </exception>
    /// <exception cref="PluginHttpException">The body is too large, arrives too slowly or breaks off.</exception>
    private async Task<DigitalOceanAnswer> ClassifyAsync(
        DigitalOceanCall call,
        HttpResponseMessage response,
        int status,
        bool readBody,
        CancellationToken ct)
    {
        if (response.IsSuccessStatusCode)
        {
            return await ReadSuccessAsync(call, response, status, readBody, ct);
        }

        var errorText = await ReadTextAsync(response, ct);
        var errorId = ReadErrorId(errorText);
        if (DigitalOceanErrors.Classify(status, errorId, call.InvalidInputIsFinal) is { } failure)
        {
            _logger.LogWarning("DigitalOcean {Operation} was refused (HTTP {Status}).", call.Operation, status);
            return new DigitalOceanAnswer(status, string.Empty, failure);
        }

        var known = DigitalOceanErrors.SafeId(errorId);
        throw new DigitalOceanApiException(
            DigitalOceanErrors.KindOf(status),
            call.Operation,
            status,
            known is null ? "unexpected answer" : $"unexpected answer ({known})");
    }

    /// <summary>
    /// Reads a successful answer: its body, or nothing for a call that carries none.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <param name="response">The answer, whose headers have been read.</param>
    /// <param name="status">The HTTP status.</param>
    /// <param name="readBody">Whether the call expects a body.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The success.</returns>
    /// <exception cref="DigitalOceanApiException">
    /// A call that expects no body was answered with anything but HTTP 204.
    /// </exception>
    /// <exception cref="PluginHttpException">The body is too large, arrives too slowly or breaks off.</exception>
    private async Task<DigitalOceanAnswer> ReadSuccessAsync(
        DigitalOceanCall call,
        HttpResponseMessage response,
        int status,
        bool readBody,
        CancellationToken ct)
    {
        if (readBody)
        {
            var text = await ReadTextAsync(response, ct);
            return new DigitalOceanAnswer(status, text, null);
        }

        if (status != NoContentStatus)
        {
            throw new DigitalOceanApiException(
                DigitalOceanApiFailureKind.InvalidAnswer,
                call.Operation,
                status,
                "the answer is not the empty one the call expects");
        }

        return new DigitalOceanAnswer(status, string.Empty, null);
    }

    /// <summary>
    /// Reads the body of an answer as UTF-8 text, within the size and deadline limits.
    /// </summary>
    /// <param name="response">The answer, whose headers have been read.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The text of the body.</returns>
    /// <exception cref="PluginHttpException">The body is too large, arrives too slowly or breaks off.</exception>
    private async Task<string> ReadTextAsync(HttpResponseMessage response, CancellationToken ct)
    {
        var bytes = await _http.ReadBoundedAsync(response, _limits.MaxResponseBytes, _limits.Timeout, ct);
        return Encoding.UTF8.GetString(bytes);
    }

    /// <summary>
    /// Turns a fault of the HTTP helper into the plugin's own exception. This is the one place the faults are mapped.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <param name="status">The HTTP status, or <see langword="null"/> when no answer had arrived.</param>
    /// <param name="exception">The fault; it holds no address, and only its kind is logged.</param>
    /// <returns>The exception to throw.</returns>
    private DigitalOceanApiException Translate(DigitalOceanCall call, int? status, PluginHttpException exception)
    {
        switch (exception.Fault)
        {
            case PluginHttpFault.TooLarge:
                return Refuse(
                    DigitalOceanApiFailureKind.TooLarge,
                    call,
                    status,
                    "the answer is larger than the plugin reads");
            case PluginHttpFault.UnexpectedHost:
                return Refuse(
                    DigitalOceanApiFailureKind.InvalidAnswer,
                    call,
                    status,
                    "the answer came from another address");
            case PluginHttpFault.TimedOut:
                return new DigitalOceanApiException(
                    DigitalOceanApiFailureKind.TimedOut,
                    call.Operation,
                    "the platform did not answer in time");
            case PluginHttpFault.Transport:
                _logger.LogWarning(
                    "DigitalOcean {Operation} could not reach the platform ({Reason}).",
                    call.Operation,
                    exception.Fault);
                return new DigitalOceanApiException(
                    DigitalOceanApiFailureKind.Unreachable,
                    call.Operation,
                    "the platform could not be reached");
            default:
                throw new InvalidOperationException("Unknown HTTP fault.");
        }
    }

    /// <summary>
    /// Builds the exception for a fault that concerns an answer, naming its HTTP status when there is one.
    /// </summary>
    /// <param name="kind">The failure kind.</param>
    /// <param name="call">The call.</param>
    /// <param name="status">The HTTP status, or <see langword="null"/>.</param>
    /// <param name="problem">The short problem.</param>
    /// <returns>The exception.</returns>
    private static DigitalOceanApiException Refuse(
        DigitalOceanApiFailureKind kind,
        DigitalOceanCall call,
        int? status,
        string problem)
    {
        return status is { } code
            ? new DigitalOceanApiException(kind, call.Operation, code, problem)
            : new DigitalOceanApiException(kind, call.Operation, problem);
    }
}
