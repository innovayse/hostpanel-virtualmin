using Innovayse.Hostpanel.Plugins.Virtualmin.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Domain.Exceptions;

/// <summary>
/// The panel did not answer in a way the plugin can act on: an unexpected HTTP status, a body that is not the remote API's
/// JSON, or a read the panel refused. The outcome of the call is then unknown, so the host treats the operation as unfinished.
/// The message names the program and the status only, never a response body.
/// </summary>
internal class VirtualminPanelException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="VirtualminPanelException"/> class.</summary>
    /// <param name="program">The program that was called.</param>
    /// <param name="statusCode">The HTTP status the panel answered, or <see langword="null"/> when the failure is not an HTTP status.</param>
    /// <param name="problem">A short description of what was wrong, with no panel text in it.</param>
    public VirtualminPanelException(VirtualminProgram program, int? statusCode, string problem)
        : base($"Virtualmin {program} failed: {problem} (HTTP status {statusCode?.ToString() ?? "none"}).")
    {
        Program = program;
        StatusCode = statusCode;
    }

    /// <summary>Gets the program that was called.</summary>
    public VirtualminProgram Program { get; }

    /// <summary>Gets the HTTP status the panel answered, or <see langword="null"/> when the failure is not an HTTP status.</summary>
    public int? StatusCode { get; }
}
