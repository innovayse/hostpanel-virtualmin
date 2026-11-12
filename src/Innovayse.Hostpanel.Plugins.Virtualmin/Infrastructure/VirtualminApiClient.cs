using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Virtualmin.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Virtualmin.Domain;
using Innovayse.Hostpanel.Plugins.Virtualmin.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Virtualmin.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Virtualmin.Infrastructure.Dtos;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Infrastructure;

/// <summary>
/// Talks to the panel's remote API through the host's <see cref="IPanelTransport"/>. Every call is a form POST to the
/// remote program address, signed in with HTTP basic authentication, so no argument, and no password, is ever in an
/// address. The transport never retries, and neither does this client: a repeat is the host's decision.
/// </summary>
internal sealed class VirtualminApiClient : IVirtualminApi
{
    /// <summary>The most bytes of an answer the client reads; a longer answer is not the remote API's.</summary>
    public const int MaxResponseBytes = 16 * 1024 * 1024;

    /// <summary>
    /// How long reading an answer's body may take, counted from the moment the headers arrived. The host's transport
    /// bounds the wait for the headers; nothing else bounds a body that stops arriving.
    /// </summary>
    public static readonly TimeSpan BodyTimeout = TimeSpan.FromSeconds(60);

    /// <summary>The path of the remote program endpoint on the panel's web interface.</summary>
    private const string RemotePath = "/virtual-server/remote.cgi";

    /// <summary>The form field that names the program to run.</summary>
    private const string ProgramField = "program";

    /// <summary>The form field that asks for a JSON answer.</summary>
    private const string JsonField = "json";

    /// <summary>The value that switches the JSON answer on.</summary>
    private const string JsonOn = "1";

    /// <summary>The authentication scheme of the credentials header.</summary>
    private const string BasicScheme = "Basic";

    /// <summary>The <c>status</c> word of a call the panel carried out.</summary>
    private const string SuccessStatus = "success";

    /// <summary>The <c>status</c> word of a call the panel refused.</summary>
    private const string FailureStatus = "failure";

    /// <summary>The <c>status</c> word of a call the remote program itself rejected before running it.</summary>
    private const string ErrorStatus = "error";

    /// <summary>The most characters of the panel's error text written to the log.</summary>
    private const int MaxLoggedErrorLength = 300;

    /// <summary>The size of the buffer the answer is read through.</summary>
    private const int ReadChunkBytes = 81920;

    /// <summary>The host's way to reach a panel.</summary>
    private readonly IPanelTransport _transport;

    /// <summary>The clock the body deadline runs on.</summary>
    private readonly TimeProvider _timeProvider;

    /// <summary>Records refusals; never an address, a password or a whole answer.</summary>
    private readonly ILogger<VirtualminApiClient> _logger;

    /// <summary>Initializes a new instance of the <see cref="VirtualminApiClient"/> class.</summary>
    /// <param name="transport">The host's way to reach a panel.</param>
    /// <param name="timeProvider">The clock the body deadline runs on.</param>
    /// <param name="logger">Records refusals.</param>
    public VirtualminApiClient(
        IPanelTransport transport,
        TimeProvider timeProvider,
        ILogger<VirtualminApiClient> logger)
    {
        _transport = transport;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    /// <inheritdoc/>
    public async Task<VirtualminReply> SendAsync(
        VirtualminEndpoint endpoint,
        VirtualminCommand command,
        CancellationToken ct)
    {
        using var client = _transport.CreateClient();
        using var request = BuildRequest(endpoint, command);
        using var response = await PostAsync(client, request, command.Program, ct);

        // A redirect to another host must not be followed: its answer is not the panel's, and the body is not read.
        if (!CameFrom(response, endpoint))
        {
            throw new VirtualminPanelException(
                command.Program,
                VirtualminFailureKind.UnexpectedHost,
                (int)response.StatusCode,
                "the answer did not come from the panel's address");
        }

        var status = (int)response.StatusCode;
        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            throw new VirtualminPanelException(
                command.Program,
                VirtualminFailureKind.CredentialsRejected,
                status,
                "the panel rejected the credentials");
        }

        if (!response.IsSuccessStatusCode)
        {
            throw new VirtualminPanelException(
                command.Program,
                VirtualminFailureKind.UnexpectedStatus,
                status,
                "unexpected HTTP status");
        }

        var body = await ReadBodyAsync(response, command.Program, ct);
        return ToReply(Deserialize(body, command.Program, status), command, status);
    }

    /// <summary>Tells whether a fault is the connection failing rather than the panel answering.</summary>
    /// <param name="ex">The fault.</param>
    /// <returns><see langword="true"/> when the fault is a failed request or a broken stream.</returns>
    private static bool IsTransportFault(Exception ex)
    {
        return ex is HttpRequestException or IOException;
    }

    /// <summary>
    /// Tells whether the answer was produced by the address the call was sent to: same scheme, host and port. A missing
    /// request on the response means the origin cannot be told, so the answer is not trusted.
    /// </summary>
    /// <param name="response">The response, whose headers have arrived.</param>
    /// <param name="endpoint">Where the call was sent.</param>
    /// <returns><see langword="true"/> when the answer came from the endpoint's own scheme, host and port.</returns>
    private static bool CameFrom(HttpResponseMessage response, VirtualminEndpoint endpoint)
    {
        var answered = response.RequestMessage?.RequestUri;
        return answered is not null
            && Uri.Compare(
                answered,
                endpoint.BaseAddress,
                UriComponents.SchemeAndServer,
                UriFormat.Unescaped,
                StringComparison.OrdinalIgnoreCase) == 0;
    }

    /// <summary>Builds the form POST for a call.</summary>
    /// <param name="endpoint">Where the panel is and who signs in.</param>
    /// <param name="command">The call.</param>
    /// <returns>The request; the caller disposes it.</returns>
    private static HttpRequestMessage BuildRequest(VirtualminEndpoint endpoint, VirtualminCommand command)
    {
        var fields = new List<KeyValuePair<string?, string?>>
        {
            new(ProgramField, VirtualminProgramNames.NameOf(command.Program)),
            new(JsonField, JsonOn),
        };
        foreach (var parameter in command.Parameters)
        {
            // A flag is sent with an empty value, which the panel reads as the switch being on.
            fields.Add(new KeyValuePair<string?, string?>(parameter.Name, parameter.Value ?? string.Empty));
        }

        var credentials = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{endpoint.UserName}:{endpoint.Password}"));
        var request = new HttpRequestMessage(HttpMethod.Post, new Uri(endpoint.BaseAddress, RemotePath))
        {
            Content = new FormUrlEncodedContent(fields),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue(BasicScheme, credentials);
        return request;
    }

    /// <summary>Parses the answer body as the remote API's JSON.</summary>
    /// <param name="body">The body text.</param>
    /// <param name="program">The program that was called, for the failure.</param>
    /// <param name="status">The HTTP status, for the failure.</param>
    /// <returns>The parsed answer.</returns>
    /// <exception cref="VirtualminPanelException">The body is not JSON of the expected shape.</exception>
    private static VirtualminReplyWire Deserialize(string body, VirtualminProgram program, int status)
    {
        try
        {
            return JsonSerializer.Deserialize<VirtualminReplyWire>(body)
                ?? throw new VirtualminPanelException(
                    program,
                    VirtualminFailureKind.MalformedAnswer,
                    status,
                    "the answer is empty");
        }
        catch (JsonException)
        {
            // The body is not quoted: it may carry a user name or a domain.
            throw new VirtualminPanelException(
                program,
                VirtualminFailureKind.MalformedAnswer,
                status,
                "the answer is not the remote API's JSON");
        }
    }

    /// <summary>Maps one block of a list answer, refusing a malformed one.</summary>
    /// <param name="wire">The block as parsed; <see langword="null"/> when the JSON held a null item.</param>
    /// <param name="command">The call that was made.</param>
    /// <param name="status">The HTTP status, for the failure.</param>
    /// <returns>The entry.</returns>
    /// <exception cref="VirtualminPanelException">
    /// The block is null, has no name or no block of values, or one of its value lists or their items is null.
    /// </exception>
    private static VirtualminEntry ToEntry(VirtualminEntryWire? wire, VirtualminCommand command, int status)
    {
        if (wire is null || string.IsNullOrEmpty(wire.Name) || wire.Values is null)
        {
            throw Malformed(command, status, "the listing holds an item that is not a named block");
        }

        var values = new Dictionary<string, IReadOnlyList<string>>();
        foreach (var pair in wire.Values)
        {
            if (pair.Value is null || pair.Value.Any(item => item is null))
            {
                throw Malformed(command, status, "the listing holds an empty value");
            }

            values[pair.Key] = pair.Value.OfType<string>().ToList();
        }

        return new VirtualminEntry(wire.Name, values);
    }

    /// <summary>Builds the failure for an answer whose listing cannot be read.</summary>
    /// <param name="command">The call that was made.</param>
    /// <param name="status">The HTTP status, for the failure.</param>
    /// <param name="problem">A short description of what was wrong, with no panel text in it.</param>
    /// <returns>The exception to throw.</returns>
    private static VirtualminPanelException Malformed(VirtualminCommand command, int status, string problem)
    {
        return new VirtualminPanelException(command.Program, VirtualminFailureKind.MalformedAnswer, status, problem);
    }

    /// <summary>
    /// Cleans the panel's error text of the call's own values and control characters, then shortens it, for the log.
    /// </summary>
    /// <param name="error">The panel's error text, or <see langword="null"/>.</param>
    /// <param name="command">The call, whose values are hidden.</param>
    /// <returns>The text to log.</returns>
    private static string Describe(string? error, VirtualminCommand command)
    {
        var text = VirtualminErrorText.Scrub(error, command);
        if (text.Length == 0)
        {
            return "no text";
        }

        if (text.Length <= MaxLoggedErrorLength)
        {
            return text;
        }

        // Cutting between the two halves of a surrogate pair would leave an invalid character in the log.
        var endsInPair = char.IsHighSurrogate(text[MaxLoggedErrorLength - 1]);
        return text[..(endsInPair ? MaxLoggedErrorLength - 1 : MaxLoggedErrorLength)];
    }

    /// <summary>
    /// Sends the request and reads the headers of the answer, wrapping a failed connection and a wait the transport's
    /// own timeout cut off.
    /// </summary>
    /// <param name="client">The client the host's transport made.</param>
    /// <param name="request">The request.</param>
    /// <param name="program">The program that was called, for the failure.</param>
    /// <param name="ct">Cancellation token of the caller.</param>
    /// <returns>The response; the caller disposes it.</returns>
    /// <exception cref="VirtualminPanelException">
    /// The panel could not be reached, the connection broke, or the headers did not arrive in time.
    /// </exception>
    private async Task<HttpResponseMessage> PostAsync(
        HttpClient client,
        HttpRequestMessage request,
        VirtualminProgram program,
        CancellationToken ct)
    {
        try
        {
            return await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        }
        catch (OperationCanceledException ex) when (!ct.IsCancellationRequested)
        {
            // The caller did not cancel, so the client's own timeout fired: the outcome is unknown, not cancelled.
            // The fault is dropped like a transport fault: only the program and its type are logged.
            _logger.LogWarning(
                "Virtualmin {Program} timed out waiting for the panel ({ErrorType}).",
                program,
                ex.GetType().Name);
            throw new VirtualminPanelException(
                program,
                VirtualminFailureKind.TimedOut,
                null,
                "the panel did not answer in time");
        }
        catch (Exception ex) when (IsTransportFault(ex))
        {
            throw TransportFailure(program, ex);
        }
    }

    /// <summary>
    /// Logs a failed connection and builds the failure that replaces it. The fault itself is dropped: its text and its
    /// inner exceptions can name the address or a credential, so only the program and the fault's type are recorded.
    /// </summary>
    /// <param name="program">The program that was called.</param>
    /// <param name="fault">The connection fault.</param>
    /// <returns>The exception to throw, with no inner exception.</returns>
    private VirtualminPanelException TransportFailure(VirtualminProgram program, Exception fault)
    {
        _logger.LogWarning(
            "Virtualmin {Program} could not reach the panel ({ErrorType}).",
            program,
            fault.GetType().Name);
        return new VirtualminPanelException(
            program,
            VirtualminFailureKind.TransportFailed,
            null,
            "the connection to the panel failed");
    }

    /// <summary>
    /// Reads the answer body, refusing one longer than <see cref="MaxResponseBytes"/> and one that does not arrive
    /// within <see cref="BodyTimeout"/>. A declared length over the limit is refused before a byte is read.
    /// </summary>
    /// <param name="response">The response, whose headers have arrived.</param>
    /// <param name="program">The program that was called, for the failure.</param>
    /// <param name="ct">Cancellation token of the caller.</param>
    /// <returns>The body text.</returns>
    /// <exception cref="VirtualminPanelException">
    /// The body is longer than the limit, arrives too slowly, or the connection broke while it was read.
    /// </exception>
    private async Task<string> ReadBodyAsync(
        HttpResponseMessage response,
        VirtualminProgram program,
        CancellationToken ct)
    {
        var status = (int)response.StatusCode;
        if (response.Content.Headers.ContentLength > MaxResponseBytes)
        {
            throw new VirtualminPanelException(
                program,
                VirtualminFailureKind.ResponseTooLarge,
                status,
                "the answer is too large");
        }

        using var deadline = new CancellationTokenSource(BodyTimeout, _timeProvider);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, deadline.Token);
        try
        {
            await using var stream = await response.Content.ReadAsStreamAsync(linked.Token);
            using var buffer = new MemoryStream();
            var chunk = new byte[ReadChunkBytes];
            int read;
            while ((read = await stream.ReadAsync(chunk, linked.Token)) > 0)
            {
                if (buffer.Length + read > MaxResponseBytes)
                {
                    throw new VirtualminPanelException(
                        program,
                        VirtualminFailureKind.ResponseTooLarge,
                        status,
                        "the answer is too large");
                }

                buffer.Write(chunk, 0, read);
            }

            return Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
        }
        catch (OperationCanceledException) when (deadline.IsCancellationRequested && !ct.IsCancellationRequested)
        {
            throw new VirtualminPanelException(
                program,
                VirtualminFailureKind.TimedOut,
                status,
                "the answer did not arrive in time");
        }
        catch (Exception ex) when (IsTransportFault(ex))
        {
            throw TransportFailure(program, ex);
        }
    }

    /// <summary>Maps the wire answer to the domain reply and logs a refusal.</summary>
    /// <param name="wire">The parsed answer.</param>
    /// <param name="command">The call that was made.</param>
    /// <param name="status">The HTTP status, for the failure.</param>
    /// <returns>The reply.</returns>
    /// <exception cref="VirtualminPanelException">
    /// The remote program refused to run commands for the user, the status word is not known, or the listing is
    /// malformed.
    /// </exception>
    private VirtualminReply ToReply(VirtualminReplyWire wire, VirtualminCommand command, int status)
    {
        if (string.Equals(wire.Status, SuccessStatus, StringComparison.OrdinalIgnoreCase))
        {
            var entries = (wire.Data ?? [])
                .Select(entry => ToEntry(entry, command, status))
                .ToList();
            return VirtualminReply.Success(entries);
        }

        if (string.Equals(wire.Status, FailureStatus, StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogWarning(
                "Virtualmin {Program} was refused by the panel: {Error}",
                command.Program,
                Describe(wire.Error, command));
            return VirtualminReply.Failure(wire.Error);
        }

        if (string.Equals(wire.Status, ErrorStatus, StringComparison.OrdinalIgnoreCase)
            && VirtualminRefusals.IsRemoteAccessDenied(wire.Error))
        {
            throw new VirtualminPanelException(
                command.Program,
                VirtualminFailureKind.AccessDenied,
                status,
                "the panel does not let this user run remote commands");
        }

        throw Malformed(command, status, "the answer has no known status");
    }
}
