using Innovayse.Hostpanel.Plugins.Virtualmin.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Domain.Exceptions;

/// <summary>
/// The panel did not answer in a way the plugin can act on: an unexpected HTTP status, rejected credentials, a body
/// that is not the remote API's JSON, a connection that failed, an answer from another host, or a refusal the plugin
/// does not recognise. The outcome of the call is then unknown, so the host treats the operation as unfinished and
/// retries it. The message names the program and the status only, never a response body and never the text of the
/// transport's own fault.
/// </summary>
internal sealed class VirtualminPanelException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="VirtualminPanelException"/> class.</summary>
    /// <param name="program">The program that was called, named in the message.</param>
    /// <param name="kind">Why the call failed.</param>
    /// <param name="statusCode">
    /// The HTTP status the panel answered, named in the message, or <see langword="null"/> when the failure is not an
    /// HTTP status.
    /// </param>
    /// <param name="problem">A short description of what was wrong, with no panel text in it.</param>
    public VirtualminPanelException(
        VirtualminProgram program,
        VirtualminFailureKind kind,
        int? statusCode,
        string problem)
        : base($"Virtualmin {program} failed: {problem} (HTTP status {statusCode?.ToString() ?? "none"}).")
    {
        Kind = kind;
    }

    /// <summary>Gets why the call failed.</summary>
    public VirtualminFailureKind Kind { get; }
}
