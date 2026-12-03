using System.Globalization;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Domain;

/// <summary>
/// The per product choices the host stores next to a package, reduced to what this plugin applies on top of the plan:
/// a disk quota, a traffic quota and whether to ask for a Let's Encrypt certificate. A value that is absent keeps what
/// the plan says.
/// </summary>
/// <param name="QuotaBlocks">The disk quota in the panel's quota blocks, or <see langword="null"/> to keep the plan's.</param>
/// <param name="BandwidthBytes">The traffic quota in bytes, or <see langword="null"/> to keep the plan's.</param>
/// <param name="LetsEncrypt"><see langword="true"/> to request a Let's Encrypt certificate once an account is created.</param>
internal sealed record VirtualminProductOptions(long? QuotaBlocks, long? BandwidthBytes, bool LetsEncrypt)
{
    /// <summary>The option that sets the disk quota, in megabytes.</summary>
    public const string DiskQuotaMbKey = "diskQuotaMb";

    /// <summary>The option that sets the traffic quota, in megabytes.</summary>
    public const string BandwidthMbKey = "bandwidthMb";

    /// <summary>The option that asks for a Let's Encrypt certificate on create; the value <c>true</c> switches it on.</summary>
    public const string LetsEncryptKey = "letsEncrypt";

    /// <summary>The largest quota accepted, in megabytes (10 TB), so a typo cannot become a limit nobody meant.</summary>
    public const long MaxMegabytes = 10_000_000;

    /// <summary>The number of bytes in a megabyte.</summary>
    private const long BytesPerMegabyte = 1024 * 1024;

    /// <summary>Gets the choice that changes nothing.</summary>
    public static VirtualminProductOptions None { get; } = new(null, null, false);

    /// <summary>Gets a value indicating whether the options set a quota the plan does not.</summary>
    public bool HasLimits => QuotaBlocks is not null || BandwidthBytes is not null;

    /// <summary>Reads the options the host stored for a product.</summary>
    /// <param name="raw">The host's key and value pairs, or <see langword="null"/> when the product has none.</param>
    /// <param name="options">The options when the values are usable; <see cref="None"/> otherwise.</param>
    /// <returns>
    /// <see langword="false"/> when a quota is not a whole number of megabytes between 1 and <see cref="MaxMegabytes"/>
    /// or the certificate option is not <c>true</c> or <c>false</c>; keys the plugin does not know are ignored.
    /// </returns>
    public static bool TryRead(IReadOnlyDictionary<string, string>? raw, out VirtualminProductOptions options)
    {
        options = None;
        if (raw is null)
        {
            return true;
        }

        long? quota = null;
        long? bandwidth = null;
        var letsEncrypt = false;
        if (raw.TryGetValue(DiskQuotaMbKey, out var quotaText))
        {
            if (!TryMegabytes(quotaText, out var megabytes))
            {
                return false;
            }

            quota = megabytes * BytesPerMegabyte / VirtualminFigures.QuotaBlockBytes;
        }

        if (raw.TryGetValue(BandwidthMbKey, out var bandwidthText))
        {
            if (!TryMegabytes(bandwidthText, out var megabytes))
            {
                return false;
            }

            bandwidth = megabytes * BytesPerMegabyte;
        }

        if (raw.TryGetValue(LetsEncryptKey, out var certificateText) && !bool.TryParse(certificateText, out letsEncrypt))
        {
            return false;
        }

        options = new VirtualminProductOptions(quota, bandwidth, letsEncrypt);
        return true;
    }

    /// <summary>Reads a whole number of megabytes.</summary>
    /// <param name="text">The stored text.</param>
    /// <param name="megabytes">The number when it is usable.</param>
    /// <returns><see langword="true"/> for a number from 1 to <see cref="MaxMegabytes"/>.</returns>
    private static bool TryMegabytes(string text, out long megabytes)
    {
        return long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out megabytes)
            && megabytes is >= 1 and <= MaxMegabytes;
    }
}
