namespace Innovayse.Hostpanel.Plugins.Virtualmin.Domain;

/// <summary>
/// Turns a listing entry into a <see cref="VirtualminDomain"/>. The only place that knows the labels and words of the
/// server listing; the way a figure is written is read by <see cref="VirtualminFigures"/>.
/// </summary>
internal static class VirtualminDomainReader
{
    /// <summary>The value words that mean a label is present but switched off.</summary>
    private static readonly string[] OffWords = ["no", "false", "0"];

    /// <summary>Reads one entry of a domain listing.</summary>
    /// <param name="entry">The entry; its name is the domain name.</param>
    /// <returns>
    /// The domain. A figure the entry does not state, states in words (such as unlimited) or states beyond the range
    /// of a long is <see langword="null"/>.
    /// </returns>
    public static VirtualminDomain Read(VirtualminEntry entry)
    {
        return new VirtualminDomain(
            entry.Name.ToLowerInvariant(),
            entry.First(VirtualminFields.PlanName),
            IsOn(entry.First(VirtualminFields.Disabled)),
            VirtualminFigures.Figure(
                entry.First(VirtualminFields.QuotaUsedBytes),
                VirtualminFigures.SingleUnit,
                allowZero: true),
            VirtualminFigures.Figure(
                entry.First(VirtualminFields.QuotaBlocks),
                VirtualminFigures.QuotaBlockBytes,
                allowZero: false),
            VirtualminFigures.Figure(
                entry.First(VirtualminFields.BandwidthByteUsage),
                VirtualminFigures.SingleUnit,
                allowZero: true),
            VirtualminFigures.Figure(
                entry.First(VirtualminFields.BandwidthByteLimit),
                VirtualminFigures.SingleUnit,
                allowZero: false),
            entry.First(VirtualminFields.Username),
            VirtualminFigures.Count(entry.First(VirtualminFields.MaximumMailboxes)),
            VirtualminFigures.Count(entry.First(VirtualminFields.MaximumDatabases)),
            VirtualminFigures.Count(entry.First(VirtualminFields.MaximumSubServers)));
    }

    /// <summary>Tells whether a flag-like label is on: it has a value and the value is not a refusal word.</summary>
    /// <param name="value">The label's value, or <see langword="null"/> when the label is missing.</param>
    /// <returns><see langword="true"/> when the label is present and not switched off.</returns>
    private static bool IsOn(string? value)
    {
        return !string.IsNullOrWhiteSpace(value) && !OffWords.Contains(value, StringComparer.OrdinalIgnoreCase);
    }
}
