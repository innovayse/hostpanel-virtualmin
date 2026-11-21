using System.Globalization;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Domain;

/// <summary>
/// Reads the figures of a listing: the one place that knows how the panel writes a number, a quantity in blocks and an
/// absent or unlimited value, shared by the reader of servers and the reader of plans.
/// </summary>
internal static class VirtualminFigures
{
    /// <summary>The size of one quota block in bytes: the panel counts a disk quota in 1 KB blocks.</summary>
    public const long QuotaBlockBytes = 1024;

    /// <summary>The size of one counted unit of a figure the panel states unscaled: single bytes, or a count of things.</summary>
    public const long SingleUnit = 1;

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
    public static long? Figure(string? value, long unitBytes, bool allowZero)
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

    /// <summary>Reads a limit that counts things, such as mailboxes or databases.</summary>
    /// <param name="value">The label's value, or <see langword="null"/> when the label is missing.</param>
    /// <returns>
    /// The limit, or <see langword="null"/> when it is missing, written in words (such as unlimited), zero (which the
    /// plugin does not take as a limit) or larger than a counted limit can be.
    /// </returns>
    public static int? Count(string? value)
    {
        var number = Figure(value, SingleUnit, allowZero: false);
        return number is <= int.MaxValue ? (int)number : null;
    }
}
