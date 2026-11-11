using Hostpanel.Sdk.Plugins.Enums;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Domain;

/// <summary>Turns the panel's error text into the reason the host understands. The text itself never leaves the plugin.</summary>
internal static class VirtualminRefusals
{
    /// <summary>The keywords to look for, strongest first, with the reason each one means. The first keyword found decides.</summary>
    private static readonly IReadOnlyList<KeyValuePair<string, PanelRefusalReason>> Rules =
    [
        new("password", PanelRefusalReason.PasswordRejected),
        new("username", PanelRefusalReason.UsernameInvalid),
        new("domain name", PanelRefusalReason.DomainInvalid),
        new("already exists", PanelRefusalReason.DomainInvalid),
        new("maximum", PanelRefusalReason.LimitReached),
        new("cannot create any more", PanelRefusalReason.LimitReached),
        new("limit", PanelRefusalReason.LimitReached),
    ];

    /// <summary>Classifies a refusal.</summary>
    /// <param name="error">The panel's error text, or <see langword="null"/> when it gave none.</param>
    /// <returns>The reason for the first keyword the text contains, <see cref="PanelRefusalReason.Other"/> when none matches.</returns>
    public static PanelRefusalReason Classify(string? error)
    {
        if (string.IsNullOrWhiteSpace(error))
        {
            return PanelRefusalReason.Other;
        }

        foreach (var rule in Rules)
        {
            if (error.Contains(rule.Key, StringComparison.OrdinalIgnoreCase))
            {
                return rule.Value;
            }
        }

        return PanelRefusalReason.Other;
    }
}
