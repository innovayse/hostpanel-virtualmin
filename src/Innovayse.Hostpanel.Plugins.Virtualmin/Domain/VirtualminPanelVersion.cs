namespace Innovayse.Hostpanel.Plugins.Virtualmin.Domain;

/// <summary>Reads the panel's version from the text of its info program.</summary>
internal static class VirtualminPanelVersion
{
    /// <summary>The longest version text the plugin passes on.</summary>
    private const int MaxLength = 64;

    /// <summary>The label of the line that holds the version, as the panel prints it, in lower case.</summary>
    private const string Label = "virtualmin version";

    /// <summary>Finds the version in what the info program printed.</summary>
    /// <param name="output">The text the call printed, one fact to a line.</param>
    /// <returns>
    /// The version, for example <c>7.9.0.pro-1</c>; null when no line states one or the text is not a version, which is
    /// no reason to fail a connection test.
    /// </returns>
    public static string? Read(string? output)
    {
        foreach (var line in (output ?? string.Empty).Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var text = line.Trim();
            if (!text.StartsWith(Label, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var value = text[Label.Length..].TrimStart(':', '=', ' ', '\t').Trim();
            return IsVersion(value) ? value : null;
        }

        return null;
    }

    /// <summary>Tells whether a text is shaped like a version: letters, digits and a few separators.</summary>
    /// <param name="value">The text.</param>
    /// <returns><see langword="true"/> for a non-empty text of the allowed characters within the length cap.</returns>
    private static bool IsVersion(string value)
    {
        return value.Length is > 0 and <= MaxLength
            && value.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_' or '+');
    }
}
