using System.Text.Json;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Support;

/// <summary>
/// Where the files of this repository are, for the tests that read them: the repository root, the plugin folder and the
/// manifest. The one place that knows the layout, so no test class finds the root on its own.
/// </summary>
internal static class PluginRepository
{
    /// <summary>The folder of the plugin project, relative to the repository root.</summary>
    private static readonly string[] PluginFolder = ["src", "Innovayse.Hostpanel.Plugins.Virtualmin"];

    /// <summary>
    /// Finds the repository root: the nearest folder above the test output that holds a solution file.
    /// </summary>
    /// <returns>The repository root folder.</returns>
    /// <exception cref="InvalidOperationException">No solution file is found above the test output.</exception>
    public static string Root()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && folder.GetFiles("*.sln").Length == 0)
        {
            folder = folder.Parent;
        }

        return folder?.FullName
            ?? throw new InvalidOperationException("The repository root was not found above the test output.");
    }

    /// <summary>Builds the path of a file or folder in the repository.</summary>
    /// <param name="parts">The path below the repository root, one entry per segment.</param>
    /// <returns>The full path.</returns>
    public static string PathTo(params string[] parts)
    {
        return Path.Combine([Root(), .. parts]);
    }

    /// <summary>Reads the manifest as written in the plugin folder.</summary>
    /// <returns>The text of <c>plugin.json</c>.</returns>
    public static string ManifestText()
    {
        return File.ReadAllText(PathTo([.. PluginFolder, "plugin.json"]));
    }

    /// <summary>Parses the manifest as written in the plugin folder.</summary>
    /// <returns>The parsed manifest; the caller disposes it.</returns>
    public static JsonDocument ReadManifest()
    {
        return JsonDocument.Parse(ManifestText());
    }
}
