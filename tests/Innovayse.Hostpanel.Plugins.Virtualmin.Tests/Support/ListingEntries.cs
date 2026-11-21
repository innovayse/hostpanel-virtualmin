using Innovayse.Hostpanel.Plugins.Virtualmin.Domain;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Support;

/// <summary>Builds the entries of a multi-line listing for the tests of the readers.</summary>
internal static class ListingEntries
{
    /// <summary>Builds an entry from label and value pairs.</summary>
    /// <param name="name">The entry's name.</param>
    /// <param name="values">The labelled values.</param>
    /// <returns>The entry.</returns>
    public static VirtualminEntry Of(string name, params (string Label, string Value)[] values)
    {
        var map = new Dictionary<string, IReadOnlyList<string>>();
        foreach (var (label, value) in values)
        {
            map[label] = [value];
        }

        return new VirtualminEntry(name, map);
    }
}
