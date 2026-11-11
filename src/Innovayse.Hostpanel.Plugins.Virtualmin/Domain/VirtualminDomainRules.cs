namespace Innovayse.Hostpanel.Plugins.Virtualmin.Domain;

/// <summary>
/// The name rules checked before anything is sent to the panel, so a malformed name never reaches it.
/// </summary>
internal static class VirtualminDomainRules
{
    /// <summary>The longest domain name in characters.</summary>
    public const int MaxDomainLength = 253;

    /// <summary>The longest label of a domain name in characters.</summary>
    public const int MaxLabelLength = 63;

    /// <summary>The longest user name in characters.</summary>
    public const int MaxUsernameLength = 32;

    /// <summary>Checks a domain name and returns it in lower case, the form the panel stores.</summary>
    /// <param name="value">The name as the host holds it.</param>
    /// <param name="domain">The normalised name when it is valid; an empty text otherwise.</param>
    /// <returns>
    /// <see langword="true"/> when the name has at least two labels of letters, digits and inner hyphens.
    /// </returns>
    public static bool TryNormalizeDomain(string? value, out string domain)
    {
        domain = string.Empty;
        if (string.IsNullOrWhiteSpace(value) || value.Length > MaxDomainLength)
        {
            return false;
        }

        var lower = value.Trim().ToLowerInvariant();
        var labels = lower.Split('.');
        if (labels.Length < 2 || !labels.All(IsLabel))
        {
            return false;
        }

        domain = lower;
        return true;
    }

    /// <summary>
    /// Checks a Unix user name: it starts with a lower-case letter or an underscore and holds lower-case letters,
    /// digits, underscores, dots and hyphens.
    /// </summary>
    /// <param name="value">The user name.</param>
    /// <returns><see langword="true"/> when the name is acceptable.</returns>
    public static bool IsUsername(string? value)
    {
        if (string.IsNullOrEmpty(value) || value.Length > MaxUsernameLength)
        {
            return false;
        }

        var first = value[0];
        if (!(first is >= 'a' and <= 'z' || first == '_'))
        {
            return false;
        }

        return value.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '_' or '.' or '-');
    }

    /// <summary>
    /// Tells whether a text holds a control character. The remote API splits a value at a line break into separate
    /// arguments, so no value that carries one may be sent.
    /// </summary>
    /// <param name="value">The text.</param>
    /// <returns><see langword="true"/> when any character is a control character.</returns>
    public static bool HasControlCharacters(string value)
    {
        return value.Any(char.IsControl);
    }

    /// <summary>Checks a password before it is sent: it is not empty and holds no control character.</summary>
    /// <param name="value">The password.</param>
    /// <returns><see langword="true"/> when the password can be sent.</returns>
    public static bool IsPassword(string? value)
    {
        return !string.IsNullOrEmpty(value) && !HasControlCharacters(value);
    }

    /// <summary>
    /// Checks an e-mail address minimally: one at sign with text on both sides, a dot in the domain part, no blank and
    /// no control character.
    /// </summary>
    /// <param name="value">The address, or <see langword="null"/>.</param>
    /// <returns>
    /// <see langword="true"/> when the address has that shape; it is a guard against sending junk, not a full address
    /// check.
    /// </returns>
    public static bool IsEmail(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Any(c => char.IsControl(c) || char.IsWhiteSpace(c)))
        {
            return false;
        }

        var parts = value.Split('@');
        return parts.Length == 2
            && parts[0].Length > 0
            && parts[1].Contains('.')
            && !parts[1].StartsWith('.')
            && !parts[1].EndsWith('.');
    }

    /// <summary>Checks one label of a domain name.</summary>
    /// <param name="label">The label.</param>
    /// <returns>
    /// <see langword="true"/> when it is 1 to 63 letters, digits or hyphens and does not start or end with a hyphen.
    /// </returns>
    private static bool IsLabel(string label)
    {
        if (label.Length is 0 or > MaxLabelLength || label[0] == '-' || label[^1] == '-')
        {
            return false;
        }

        return label.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '-');
    }
}
