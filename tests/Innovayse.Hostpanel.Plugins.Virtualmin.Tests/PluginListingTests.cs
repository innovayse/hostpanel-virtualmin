using System.Text;
using System.Text.RegularExpressions;
using Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Tests;

/// <summary>
/// What the marketplace shows for the plugin: the tags in <c>plugin.json</c> and the cover image in the
/// <c>screenshots</c> folder that ships in the package. The marketplace refuses a package whose tags or images break
/// its rules, so these tests fail first, in this repository, instead of at publish time.
/// </summary>
public sealed partial class PluginListingTests
{
    /// <summary>The most tags a manifest may list.</summary>
    private const int MaxTags = 10;

    /// <summary>The largest screenshot the marketplace accepts, in bytes (2 MiB).</summary>
    private const int MaxImageBytes = 2 * 1024 * 1024;

    /// <summary>The width every listing image has, in pixels.</summary>
    private const int ImageWidth = 1600;

    /// <summary>The height every listing image has, in pixels.</summary>
    private const int ImageHeight = 1000;

    /// <summary>The most screenshots a package may carry.</summary>
    private const int MaxScreenshots = 10;

    /// <summary>The cover file name.</summary>
    private const string CoverFile = "virtualmin-cover.webp";

    /// <summary>The manifest lists one to ten tags, each well formed, none twice.</summary>
    [Fact]
    public void Manifest_ListedTags_AreWellFormed()
    {
        var tags = ReadTags();

        Assert.NotEmpty(tags);
        Assert.True(tags.Count <= MaxTags, "A manifest lists at most 10 tags.");
        Assert.Equal(tags.Count, tags.Distinct().Count());
        Assert.All(tags, tag => Assert.Matches(TagPattern(), tag));
    }

    /// <summary>
    /// The cover is a real WebP image of exactly 1600 by 1000 pixels inside the marketplace size limit, in the folder
    /// that ships in the package.
    /// </summary>
    [Fact]
    public void Cover_WebpFile_IsExactlyTheListingSizeWithinTheMarketplaceLimits()
    {
        var bytes = File.ReadAllBytes(PluginRepository.PathTo("screenshots", CoverFile));

        AssertListingImage(bytes);
    }

    /// <summary>
    /// Every image in the screenshots folder is a real WebP of exactly 1600 by 1000 pixels inside the marketplace size
    /// limit, there are at most ten, and each has its editable SVG source in the design folder.
    /// </summary>
    [Fact]
    public void Screenshots_WebpFiles_AreTheListingSizeWithinTheLimitsAndHaveSources()
    {
        var files = Directory.GetFiles(PluginRepository.PathTo("screenshots"), "*.webp");

        Assert.InRange(files.Length, 2, MaxScreenshots);
        foreach (var file in files)
        {
            AssertListingImage(File.ReadAllBytes(file));
            var source = PluginRepository.PathTo("design", Path.GetFileNameWithoutExtension(file) + ".svg");
            Assert.True(File.Exists(source), file + " needs its SVG source");
        }
    }

    /// <summary>
    /// The editable source of the cover stays in the repository, so the picture can be changed without redrawing it.
    /// </summary>
    [Fact]
    public void Cover_SvgSource_StaysInTheRepository()
    {
        var path = PluginRepository.PathTo("design", "virtualmin-cover.svg");

        Assert.True(File.Exists(path));
        Assert.Contains("<svg", File.ReadAllText(path), StringComparison.Ordinal);
    }

    /// <summary>A tag: 2 to 30 lowercase letters, digits or hyphens.</summary>
    /// <returns>The pattern.</returns>
    [GeneratedRegex("^[a-z0-9-]{2,30}$", RegexOptions.CultureInvariant)]
    private static partial Regex TagPattern();

    /// <summary>Checks one listing image: its size in bytes and its size in pixels.</summary>
    /// <param name="bytes">The file content.</param>
    private static void AssertListingImage(byte[] bytes)
    {
        var size = ReadWebpSize(bytes);

        Assert.InRange(bytes.Length, 1, MaxImageBytes);
        Assert.NotNull(size);
        Assert.Equal((ImageWidth, ImageHeight), size!.Value);
    }

    /// <summary>Reads the tags of the manifest as written in the repository.</summary>
    /// <returns>The tags, or an empty list when the manifest lists none.</returns>
    private static List<string> ReadTags()
    {
        using var manifest = PluginRepository.ReadManifest();
        if (!manifest.RootElement.TryGetProperty("tags", out var tags))
        {
            return [];
        }

        return tags.EnumerateArray().Select(tag => tag.GetString() ?? string.Empty).ToList();
    }

    /// <summary>Reads the pixel size of a WebP image from its header.</summary>
    /// <param name="bytes">The file content.</param>
    /// <returns>
    /// The width and height, or <see langword="null"/> when the content is not a lossy or lossless WebP image.
    /// </returns>
    private static (int Width, int Height)? ReadWebpSize(byte[] bytes)
    {
        if (bytes.Length < 30
            || Encoding.ASCII.GetString(bytes, 0, 4) != "RIFF"
            || Encoding.ASCII.GetString(bytes, 8, 4) != "WEBP")
        {
            return null;
        }

        var chunk = Encoding.ASCII.GetString(bytes, 12, 4);
        if (chunk == "VP8 ")
        {
            return (BitConverter.ToUInt16(bytes, 26) & 0x3FFF, BitConverter.ToUInt16(bytes, 28) & 0x3FFF);
        }

        if (chunk == "VP8L")
        {
            var bits = BitConverter.ToUInt32(bytes, 21);
            return ((int)(bits & 0x3FFF) + 1, (int)((bits >> 14) & 0x3FFF) + 1);
        }

        if (chunk == "VP8X")
        {
            var width = (bytes[24] | (bytes[25] << 8) | (bytes[26] << 16)) + 1;
            var height = (bytes[27] | (bytes[28] << 8) | (bytes[29] << 16)) + 1;
            return (width, height);
        }

        return null;
    }
}
