using System.Globalization;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Domain;

/// <summary>
/// Turns a listing entry into a <see cref="VirtualminDomain"/>. The only place that knows the units and words of the
/// listing.
/// </summary>
internal static class VirtualminDomainReader
{
    /// <summary>The size of one quota block in bytes: the panel counts a disk quota in 1 KB blocks.</summary>
    public const long QuotaBlockBytes = 1024;

    /// <summary>The size of one counted unit of a figure the panel states in single bytes.</summary>
    private const long ByteUnit = 1;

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
            Figure(entry.First(VirtualminFields.QuotaUsedBytes), ByteUnit, allowZero: true),
            Figure(entry.First(VirtualminFields.QuotaBlocks), QuotaBlockBytes, allowZero: false),
            Figure(entry.First(VirtualminFields.BandwidthByteUsage), ByteUnit, allowZero: true),
            Figure(entry.First(VirtualminFields.BandwidthByteLimit), ByteUnit, allowZero: false),
            entry.First(VirtualminFields.Username));
    }

    /// <summary>Tells whether a flag-like label is on: it has a value and the value is not a refusal word.</summary>
    /// <param name="value">The label's value, or <see langword="null"/> when the label is missing.</param>
    /// <returns><see langword="true"/> when the label is present and not switched off.</returns>
    private static bool IsOn(string? value)
    {
        return !string.IsNullOrWhiteSpace(value) && !OffWords.Contains(value, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Reads a whole-number figure and scales it to bytes.</summary>
    /// <param name="value">The label's value, or <see langword="null"/> when the label is missing.</param>
    /// <param name="unitBytes">How many bytes one counted unit is.</param>
    /// <param name="allowZero">
    /// Whether zero is a real figure; for a limit zero means no limit, so it reads as <see langword="null"/>.
    /// </param>
    /// <returns>
    /// The figure in bytes, or <see langword="null"/> when it is missing, not a number, an unlimited zero, or too large
    /// to be counted in bytes.
    /// </returns>
    private static long? Figure(string? value, long unitBytes, bool allowZero)
    {
        if (!long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var number))
        {
            return null;
        }

        if (number == 0 && !allowZero)
        {
            return null;
        }

        // A figure the panel reports in blocks can overflow once it is scaled; an unusable figure is no figure.
        return number > long.MaxValue / unitBytes ? null : number * unitBytes;
    }
}
