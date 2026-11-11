using Innovayse.Hostpanel.Plugins.Virtualmin.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Domain.Exceptions;

/// <summary>The panel rejected the saved credentials (HTTP 401 or 403). The plugin turns it into an access-denied refusal.</summary>
internal sealed class VirtualminAccessDeniedException : VirtualminPanelException
{
    /// <summary>Initializes a new instance of the <see cref="VirtualminAccessDeniedException"/> class.</summary>
    /// <param name="program">The program that was called.</param>
    /// <param name="statusCode">The HTTP status the panel answered.</param>
    public VirtualminAccessDeniedException(VirtualminProgram program, int statusCode)
        : base(program, statusCode, "the panel rejected the credentials")
    {
    }
}
