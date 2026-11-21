using Hostpanel.Sdk.Plugins.Enums;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Domain;

/// <summary>
/// The account levels the plugin serves. An account here is a virtual server named by its domain, which is an ordinary
/// hosting account; a reseller has no domain to be named by, so the plugin refuses that level instead of creating or
/// listing user accounts in its place.
/// </summary>
internal static class VirtualminAccountLevels
{
    /// <summary>Tells whether the plugin serves an account level.</summary>
    /// <param name="level">The level the host asked for, or <see langword="null"/> for the panel's default.</param>
    /// <returns><see langword="true"/> for the ordinary account level or no level; <see langword="false"/> for a reseller.</returns>
    public static bool IsSupported(PanelAccountLevel? level)
    {
        return level is null or PanelAccountLevel.User;
    }
}
