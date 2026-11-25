namespace Innovayse.Hostpanel.Plugins.Virtualmin.Domain.Enums;

/// <summary>
/// Why a call to the panel ended without an answer the plugin can act on, so a caller can tell a rejected sign in
/// from a panel that does not speak its remote API.
/// </summary>
internal enum VirtualminFailureKind
{
    /// <summary>The panel answered an HTTP status that is not a success and not a credential rejection.</summary>
    UnexpectedStatus = 1,

    /// <summary>The panel answered HTTP 401 or 403: the user name or the password is wrong.</summary>
    CredentialsRejected = 2,

    /// <summary>
    /// The panel signed the user in but its remote API refused to run commands for that user: HTTP 200 with the status
    /// word <c>error</c> and the sentence the remote program prints for a user without the permission.
    /// </summary>
    AccessDenied = 3,

    /// <summary>The answer is longer than the plugin reads.</summary>
    ResponseTooLarge = 4,

    /// <summary>The answer did not arrive in full within the time the plugin waits for a body.</summary>
    TimedOut = 5,

    /// <summary>The answer is not the remote API's JSON, or holds a listing the plugin cannot read.</summary>
    MalformedAnswer = 6,

    /// <summary>The panel refused a read, so nothing can be said about what it holds.</summary>
    ReadRefused = 7,

    /// <summary>The panel refused a change for a reason the plugin does not recognise as final.</summary>
    UnrecognisedRefusal = 8,

    /// <summary>
    /// The panel could not be reached, or the connection broke before the answer was complete, so the outcome of the
    /// call is unknown.
    /// </summary>
    TransportFailed = 9,

    /// <summary>
    /// The answer did not come from the panel the call was sent to (a redirect to another host), so it is not read.
    /// </summary>
    UnexpectedHost = 10,

    /// <summary>
    /// The panel's remote API does not have the program that was called (an older Virtualmin): HTTP 200 with the status
    /// word <c>error</c> and the sentence the remote program prints for an unknown program.
    /// </summary>
    ProgramMissing = 11,
}
