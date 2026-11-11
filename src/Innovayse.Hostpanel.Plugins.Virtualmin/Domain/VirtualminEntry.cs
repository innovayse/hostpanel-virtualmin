namespace Innovayse.Hostpanel.Plugins.Virtualmin.Domain;

/// <summary>One block of a multi-line list answer: a name and the labelled values under it.</summary>
/// <param name="Name">The entry's name: a domain name for a server, a plan name for a plan.</param>
/// <param name="Values">
/// The values by label. A label can repeat, so each holds a list; label case is not significant.
/// </param>
internal sealed record VirtualminEntry(string Name, IReadOnlyDictionary<string, IReadOnlyList<string>> Values)
{
    /// <summary>Reads the first value of a label.</summary>
    /// <param name="label">The label as the panel prints it; compared without regard to case.</param>
    /// <returns>
    /// The first value, trimmed, or <see langword="null"/> when the label is missing or has no value.
    /// </returns>
    public string? First(string label)
    {
        foreach (var pair in Values)
        {
            if (string.Equals(pair.Key, label, StringComparison.OrdinalIgnoreCase))
            {
                return pair.Value.Count == 0 ? null : pair.Value[0].Trim();
            }
        }

        return null;
    }
}
