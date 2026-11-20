namespace Innovayse.Hostpanel.Plugins.Virtualmin.Domain;

/// <summary>Reads the answer of a list call that prints names only.</summary>
internal static class VirtualminDomainNames
{
    /// <summary>Reads the names an answer holds.</summary>
    /// <param name="output">
    /// The text the call printed: one domain name to a line. Null when the answer carried no <c>output</c> member at all.
    /// </param>
    /// <returns>
    /// The names in lower case, without repeats, in ordinal order; empty when the text is empty or holds none. Null when
    /// the answer has no output, or when a line is not a domain name, because the answer is then not the one that was
    /// asked for.
    /// </returns>
    public static IReadOnlyList<string>? Read(string? output)
    {
        // A panel that holds no servers still prints an output member, empty; a missing one is not the list asked for.
        if (output is null)
        {
            return null;
        }

        var names = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var text = line.Trim();
            if (text.Length == 0)
            {
                continue;
            }

            if (!VirtualminDomainRules.TryNormalizeDomain(text, out var domain))
            {
                return null;
            }

            names.Add(domain);
        }

        return names.ToList();
    }
}
