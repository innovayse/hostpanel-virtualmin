using System.Text;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Domain;

/// <summary>
/// Where one server's remote API is and the account the plugin signs in with. The password is printed masked.
/// </summary>
/// <param name="BaseAddress">The address of the panel's web interface: scheme, host and port, with no path.</param>
/// <param name="UserName">The panel user that makes the calls.</param>
/// <param name="Password">The panel user's password. Secret.</param>
internal sealed record VirtualminEndpoint(Uri BaseAddress, string UserName, string Password)
{
    /// <summary>
    /// Gets the address of the panel's own login page, the plain address the host shows to the client. It carries no
    /// session.
    /// </summary>
    public string ControlPanelUrl => BaseAddress.ToString();

    /// <summary>
    /// Prints the record without its secret member, so the generated <c>ToString</c> never reveals it.
    /// </summary>
    /// <param name="builder">The builder the generated <c>ToString</c> is assembling.</param>
    /// <returns>Always <see langword="true"/>: members are written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("BaseAddress = ").Append(BaseAddress);
        builder.Append(", UserName = ").Append(UserName);
        builder.Append(", Password = ").Append(VirtualminSecrets.Mask);
        return true;
    }
}
