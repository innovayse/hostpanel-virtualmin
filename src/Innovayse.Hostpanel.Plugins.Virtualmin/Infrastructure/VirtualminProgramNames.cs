using Innovayse.Hostpanel.Plugins.Virtualmin.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Infrastructure;

/// <summary>The wire name of each remote API program, written once.</summary>
internal static class VirtualminProgramNames
{
    /// <summary>Gives the name the remote API knows a program by.</summary>
    /// <param name="program">The program.</param>
    /// <returns>The wire name.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="program"/> is not a defined program.</exception>
    public static string NameOf(VirtualminProgram program)
    {
        return program switch
        {
            VirtualminProgram.CreateDomain => "create-domain",
            VirtualminProgram.DisableDomain => "disable-domain",
            VirtualminProgram.EnableDomain => "enable-domain",
            VirtualminProgram.DeleteDomain => "delete-domain",
            VirtualminProgram.ModifyDomain => "modify-domain",
            VirtualminProgram.ListDomains => "list-domains",
            VirtualminProgram.ListPlans => "list-plans",
            VirtualminProgram.CreateLoginLink => "create-login-link",
            VirtualminProgram.Info => "info",
            VirtualminProgram.GenerateLetsEncryptCert => "generate-letsencrypt-cert",
            _ => throw new ArgumentOutOfRangeException(nameof(program), program, "The program has no wire name."),
        };
    }
}
