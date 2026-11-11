namespace Innovayse.Hostpanel.Plugins.Virtualmin.Domain;

/// <summary>
/// The one place that says how a secret value is printed, so no record shows a password in a log line.
/// </summary>
internal static class VirtualminSecrets
{
    /// <summary>What is printed instead of a secret value.</summary>
    public const string Mask = "***";
}
