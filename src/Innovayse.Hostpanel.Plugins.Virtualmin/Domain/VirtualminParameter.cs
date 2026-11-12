using System.Text;
using Hostpanel.Sdk.Plugins.Diagnostics;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Domain;

/// <summary>One argument of a remote API call. A flag has no value; a secret value is never printed.</summary>
/// <param name="Name">The argument name as the panel's command line spells it, without the leading dashes.</param>
/// <param name="Value">The argument value, or <see langword="null"/> for a flag.</param>
/// <param name="IsSecret"><see langword="true"/> when the value is a password, so the printed form hides it.</param>
internal sealed record VirtualminParameter(string Name, string? Value, bool IsSecret)
{
    /// <summary>Builds an argument that is only switched on.</summary>
    /// <param name="name">The argument name.</param>
    /// <returns>The flag.</returns>
    public static VirtualminParameter Flag(string name)
    {
        return new VirtualminParameter(name, null, false);
    }

    /// <summary>Builds an argument with a plain value.</summary>
    /// <param name="name">The argument name.</param>
    /// <param name="value">The value.</param>
    /// <returns>The argument.</returns>
    public static VirtualminParameter Text(string name, string value)
    {
        return new VirtualminParameter(name, value, false);
    }

    /// <summary>Builds an argument whose value is a secret.</summary>
    /// <param name="name">The argument name.</param>
    /// <param name="value">The secret value.</param>
    /// <returns>The argument.</returns>
    public static VirtualminParameter Secret(string name, string value)
    {
        return new VirtualminParameter(name, value, true);
    }

    /// <summary>
    /// Prints the record without its secret value, so the generated <c>ToString</c> never reveals it.
    /// </summary>
    /// <param name="builder">The builder the generated <c>ToString</c> is assembling.</param>
    /// <returns>Always <see langword="true"/>: members are written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Name = ").Append(Name);
        builder.Append(", Value = ").Append(IsSecret ? SecretMask.Text : Value);
        return true;
    }
}
