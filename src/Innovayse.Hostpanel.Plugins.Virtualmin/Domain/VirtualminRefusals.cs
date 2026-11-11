using Hostpanel.Sdk.Plugins.Enums;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Domain;

/// <summary>
/// Turns the panel's error text into the reason the host understands, for the refusals the plugin recognises as final. The text
/// itself never leaves the plugin, and a text the plugin does not recognise is not a refusal at all: the caller treats it as an
/// unknown outcome, so the host retries instead of being told something the plugin guessed.
/// </summary>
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

    /// <summary>
    /// Classifies a refusal. The text is first cleaned of the call's own values, so an echoed domain such as
    /// <c>mypassword.com</c> decides nothing, and a password reason is only possible for a call that carries a password.
    /// </summary>
    /// <param name="error">The panel's error text, or <see langword="null"/> when it gave none.</param>
    /// <param name="command">The call the text answers.</param>
    /// <returns>The reason for the first keyword the cleaned text contains, or <see langword="null"/> when no keyword is recognised.</returns>
    public static PanelRefusalReason? Classify(string? error, VirtualminCommand command)
    {
        var text = VirtualminErrorText.Scrub(error, command);
        if (text.Length == 0)
        {
            return null;
        }

        var carriesPassword = command.Parameters.Any(parameter => parameter.IsSecret);
        foreach (var rule in Rules)
        {
            if (rule.Value == PanelRefusalReason.PasswordRejected && !carriesPassword)
            {
                continue;
            }

            if (text.Contains(rule.Key, StringComparison.OrdinalIgnoreCase))
            {
                return rule.Value;
            }
        }

        return null;
    }
}
