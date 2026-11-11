using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Dtos;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure;

/// <summary>
/// Sends one call on the client the host's transport provides and reads its answer. Each call has a deadline and
/// reads at most a limited number of bytes (see <see cref="DigitalOceanRequestLimits"/>). A success is the JSON the
/// caller asked for. An error answer is decided from its HTTP status and its short id alone
/// (<see cref="DigitalOceanErrors.Classify"/>): a clear, final refusal comes back as a failure, everything else (a
/// rate limit, a server error, a body that is not the platform's JSON, a call that is too slow) is thrown. It logs
/// the label of the call and the HTTP status, and nothing the platform said.
/// </summary>
internal sealed class DigitalOceanSender
{
    /// <summary>
    /// The media type the plugin asks the platform to answer in and sends.
    /// </summary>
    private const string JsonMediaType = "application/json";

    /// <summary>
    /// How the plugin reads and writes JSON; the wire names are pinned on the Wire records.
    /// </summary>
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// The client from the host's transport; the host owns its connection pool.
    /// </summary>
    private readonly HttpClient _http;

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
    /// <param name="logger">Structured logger.</param>
    public DigitalOceanSender(
        HttpClient http,
        DigitalOceanEndpoint endpoint,
        DigitalOceanRequestLimits limits,
        ILogger logger)
    {
        _http = http;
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
    /// Sends a call whose success carries no body, such as a delete.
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
                ?? throw new DigitalOceanApiException(call.Operation, answer.Status, "the answer is empty");
        }
        catch (JsonException)
        {
            throw new DigitalOceanApiException(call.Operation, answer.Status, "the answer is not the expected JSON");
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
    /// Sends a call under its deadline.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <param name="readBody">Whether the body of a success is read.</param>
    /// <param name="ct">The caller's cancellation token.</param>
    /// <returns>The success or the clear, final refusal.</returns>
    /// <exception cref="DigitalOceanApiException">
    /// The platform answered something that leaves the outcome unknown, or did not answer in time.
    /// </exception>
    private async Task<DigitalOceanAnswer> ExchangeAsync(DigitalOceanCall call, bool readBody, CancellationToken ct)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(_limits.Timeout);
        try
        {
            return await ExchangeUnderDeadlineAsync(call, readBody, deadline.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new DigitalOceanApiException(call.Operation, "the platform did not answer in time");
        }
    }

    /// <summary>
    /// Sends a call and classifies the answer.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <param name="readBody">Whether the body of a success is read.</param>
    /// <param name="ct">Cancellation token that carries the deadline.</param>
    /// <returns>The success or the clear, final refusal.</returns>
    /// <exception cref="DigitalOceanApiException">
    /// The platform answered something that leaves the outcome unknown.
    /// </exception>
    private async Task<DigitalOceanAnswer> ExchangeUnderDeadlineAsync(
        DigitalOceanCall call,
        bool readBody,
        CancellationToken ct)
    {
        using var message = new HttpRequestMessage(call.Method, _endpoint.Resolve(call.Path, call.Query));
        message.Headers.Authorization = _endpoint.Authorization();
        message.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(JsonMediaType));
        if (call.Body is { } body)
        {
            message.Content = JsonContent.Create(body, body.GetType(), null, Json);
        }

        using var response = await _http.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, ct);
        var status = (int)response.StatusCode;
        if (response.IsSuccessStatusCode)
        {
            var text = readBody
                ? await DigitalOceanBodyReader.ReadAsync(response, call.Operation, status, _limits.MaxResponseBytes, ct)
                : string.Empty;
            return new DigitalOceanAnswer(status, text, null);
        }

        var errorText = await DigitalOceanBodyReader.ReadAsync(
            response,
            call.Operation,
            status,
            _limits.MaxResponseBytes,
            ct);
        var errorId = ReadErrorId(errorText);
        if (DigitalOceanErrors.Classify(status, errorId, call.InvalidInputIsFinal) is { } failure)
        {
            _logger.LogWarning("DigitalOcean {Operation} was refused (HTTP {Status}).", call.Operation, status);
            return new DigitalOceanAnswer(status, string.Empty, failure);
        }

        var known = DigitalOceanErrors.SafeId(errorId);
        throw new DigitalOceanApiException(
            call.Operation,
            status,
            known is null ? "unexpected answer" : $"unexpected answer ({known})");
    }
}
