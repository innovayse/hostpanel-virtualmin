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
/// Talks to the panel's remote API through the host's <see cref="IPanelTransport"/>. Every call is a form POST to the remote
/// program address, signed in with HTTP basic authentication, so no argument, and no password, is ever in an address.
/// The transport never retries, and neither does this client: a repeat is the host's decision.
/// </summary>
internal sealed class VirtualminApiClient : IVirtualminApi
{
    /// <summary>The path of the remote program endpoint on the panel's web interface.</summary>
    private const string RemotePath = "/virtual-server/remote.cgi";

    /// <summary>The form field that names the program to run.</summary>
    private const string ProgramField = "program";

    /// <summary>The form field that asks for a JSON answer.</summary>
    private const string JsonField = "json";

    /// <summary>The value that switches the JSON answer on.</summary>
    private const string JsonOn = "1";

    /// <summary>The <c>status</c> word of a call the panel carried out.</summary>
    private const string SuccessStatus = "success";

    /// <summary>The <c>status</c> word of a call the panel refused.</summary>
    private const string FailureStatus = "failure";

    /// <summary>The most bytes of an answer the client reads; a longer answer is not the remote API's.</summary>
    private const int MaxResponseBytes = 16 * 1024 * 1024;

    /// <summary>The most characters of the panel's error text written to the log.</summary>
    private const int MaxLoggedErrorLength = 300;

    /// <summary>The size of the buffer the answer is read through.</summary>
    private const int ReadChunkBytes = 81920;

    /// <summary>The host's way to reach a panel.</summary>
    private readonly IPanelTransport _transport;

    /// <summary>Records refusals; never an address, a password or a whole answer.</summary>
    private readonly ILogger<VirtualminApiClient> _logger;

    /// <summary>Initializes a new instance of the <see cref="VirtualminApiClient"/> class.</summary>
    /// <param name="transport">The host's way to reach a panel.</param>
    /// <param name="logger">Records refusals.</param>
    public VirtualminApiClient(IPanelTransport transport, ILogger<VirtualminApiClient> logger)
    {
        _transport = transport;
        _logger = logger;
    }

    /// <inheritdoc/>
    public async Task<VirtualminReply> SendAsync(VirtualminEndpoint endpoint, VirtualminCommand command, CancellationToken ct)
    {
        var client = _transport.CreateClient();
        using var request = BuildRequest(endpoint, command);
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);

        var status = (int)response.StatusCode;
        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            throw new VirtualminAccessDeniedException(command.Program, status);
        }

        if (!response.IsSuccessStatusCode)
        {
            throw new VirtualminPanelException(command.Program, status, "unexpected HTTP status");
        }

        var body = await ReadBodyAsync(response, command.Program, ct);
        return ToReply(Deserialize(body, command.Program, status), command, status);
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
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", credentials);
        return request;
    }

    /// <summary>Reads the answer body, refusing one longer than <see cref="MaxResponseBytes"/>.</summary>
    /// <param name="response">The response.</param>
    /// <param name="program">The program that was called, for the failure.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The body text.</returns>
    /// <exception cref="VirtualminPanelException">The body is longer than the limit.</exception>
    private static async Task<string> ReadBodyAsync(HttpResponseMessage response, VirtualminProgram program, CancellationToken ct)
    {
        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var buffer = new MemoryStream();
        var chunk = new byte[ReadChunkBytes];
        int read;
        while ((read = await stream.ReadAsync(chunk, ct)) > 0)
        {
            if (buffer.Length + read > MaxResponseBytes)
            {
                throw new VirtualminPanelException(program, (int)response.StatusCode, "the answer is too large");
            }

            buffer.Write(chunk, 0, read);
        }

        return Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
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
                ?? throw new VirtualminPanelException(program, status, "the answer is empty");
        }
        catch (JsonException)
        {
            // The body is not quoted: it may carry a user name or a domain.
            throw new VirtualminPanelException(program, status, "the answer is not the remote API's JSON");
        }
    }

    /// <summary>Maps the wire answer to the domain reply and logs a refusal.</summary>
    /// <param name="wire">The parsed answer.</param>
    /// <param name="command">The call that was made.</param>
    /// <param name="status">The HTTP status, for the failure.</param>
    /// <returns>The reply.</returns>
    /// <exception cref="VirtualminPanelException">The status word is neither <c>success</c> nor <c>failure</c>, or the listing is malformed.</exception>
    private VirtualminReply ToReply(VirtualminReplyWire wire, VirtualminCommand command, int status)
    {
        if (string.Equals(wire.Status, SuccessStatus, StringComparison.OrdinalIgnoreCase))
        {
            var entries = (wire.Data ?? [])
                .Select(entry => ToEntry(entry, command, status))
                .OfType<VirtualminEntry>()
                .ToList();
            return VirtualminReply.Success(entries);
        }

        if (string.Equals(wire.Status, FailureStatus, StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogWarning("Virtualmin {Program} was refused by the panel: {Error}", command.Program, Describe(wire.Error, command));
            return VirtualminReply.Failure(wire.Error);
        }

        throw new VirtualminPanelException(command.Program, status, "the answer has no known status");
    }

    /// <summary>Maps one block of a list answer, refusing a malformed one.</summary>
    /// <param name="wire">The block as parsed; <see langword="null"/> when the JSON held a null item.</param>
    /// <param name="command">The call that was made.</param>
    /// <param name="status">The HTTP status, for the failure.</param>
    /// <returns>The entry, or <see langword="null"/> for a top-level line that is a plain label and value, not a block of values.</returns>
    /// <exception cref="VirtualminPanelException">The block, one of its value lists or one of their items is null.</exception>
    private static VirtualminEntry? ToEntry(VirtualminEntryWire? wire, VirtualminCommand command, int status)
    {
        if (wire is null)
        {
            throw new VirtualminPanelException(command.Program, status, "the listing holds an empty item");
        }

        if (wire.Values is null)
        {
            return null;
        }

        var values = new Dictionary<string, IReadOnlyList<string>>();
        foreach (var pair in wire.Values)
        {
            if (pair.Value is null || pair.Value.Any(item => item is null))
            {
                throw new VirtualminPanelException(command.Program, status, "the listing holds an empty value");
            }

            values[pair.Key] = pair.Value.OfType<string>().ToList();
        }

        return string.IsNullOrEmpty(wire.Name) ? null : new VirtualminEntry(wire.Name, values);
    }

    /// <summary>Cleans the panel's error text of the call's own values and control characters, then shortens it, for the log.</summary>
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

        return text.Length <= MaxLoggedErrorLength ? text : text[..MaxLoggedErrorLength];
    }
}
