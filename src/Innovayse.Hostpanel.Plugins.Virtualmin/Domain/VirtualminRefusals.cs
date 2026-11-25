using Hostpanel.Sdk.Plugins.Enums;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Domain;

/// <summary>
/// Turns the panel's error text into the reason the host understands, for the refusals the plugin recognises as final.
/// The text itself never leaves the plugin, and a text the plugin does not recognise is not a refusal at all: the
/// caller treats it as an unknown outcome, so the host retries instead of being told something the plugin guessed.
/// </summary>
internal static class VirtualminRefusals
{
    /// <summary>
    /// The sentence the remote program prints for a panel user who may not run remote commands. It is the one text that
    /// means "signed in, but not allowed", as opposed to the HTTP statuses that mean the credentials are wrong.
    /// </summary>
    public const string RemoteCommandsDenied = "You are not allowed to run remote commands";

    /// <summary>
    /// The start of the sentence the remote program prints for a program the panel does not have, as in the panel's own
    /// language file (<c>remote_eprogram2</c>, "Remote program NAME does not exist").
    /// </summary>
    public const string ProgramMissingStart = "Remote program ";

    /// <summary>The end of the sentence the remote program prints for a program the panel does not have.</summary>
    public const string ProgramMissingEnd = " does not exist";

    /// <summary>
    /// The keywords to look for, strongest first, with the reason they mean. A rule holds when the text contains all of
    /// its keywords; the first rule that holds decides.
    /// </summary>
    private static readonly IReadOnlyList<(string[] Keywords, PanelRefusalReason Reason)> Rules =
    [
        (new[] { "password" }, PanelRefusalReason.PasswordRejected),
        (new[] { "username" }, PanelRefusalReason.UsernameInvalid),
        (new[] { "domain name" }, PanelRefusalReason.DomainInvalid),
        (new[] { "virtual server", "already exists" }, PanelRefusalReason.DomainInvalid),
        (new[] { "maximum" }, PanelRefusalReason.LimitReached),
        (new[] { "cannot create any more" }, PanelRefusalReason.LimitReached),
        (new[] { "limit" }, PanelRefusalReason.LimitReached),
    ];

    /// <summary>
    /// Tells whether an error is the remote program's refusal to run commands for the signed-in user.
    /// </summary>
    /// <param name="error">The panel's error text, or <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when the text holds the permission sentence.</returns>
    public static bool IsRemoteAccessDenied(string? error)
    {
        return error is not null && error.Contains(RemoteCommandsDenied, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Tells whether an error is the remote program's answer for a program the panel does not have, which is what an
    /// older Virtualmin answers to a program added later.
    /// </summary>
    /// <param name="error">The panel's error text, or <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when the text is the unknown program sentence.</returns>
    public static bool IsProgramMissing(string? error)
    {
        return error is not null
            && error.Contains(ProgramMissingStart, StringComparison.OrdinalIgnoreCase)
            && error.Contains(ProgramMissingEnd, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Classifies a refusal. The text is first cleaned of the call's own values, so an echoed domain such as
    /// <c>mypassword.com</c> decides nothing, and a password reason is only possible for a call that carries a
    /// password.
    /// </summary>
    /// <param name="error">The panel's error text, or <see langword="null"/> when it gave none.</param>
    /// <param name="command">The call the text answers.</param>
    /// <returns>
    /// The reason for the first rule the cleaned text satisfies, or <see langword="null"/> when no rule is satisfied.
    /// </returns>
    public static PanelRefusalReason? Classify(string? error, VirtualminCommand command)
    {
        var text = VirtualminErrorText.Scrub(error, command);
        if (text.Length == 0)
        {
            return null;
        }

        var carriesPassword = command.Parameters.Any(parameter => parameter.IsSecret);
        foreach (var (keywords, reason) in Rules)
        {
            if (reason == PanelRefusalReason.PasswordRejected && !carriesPassword)
            {
                continue;
            }

            if (keywords.All(keyword => text.Contains(keyword, StringComparison.OrdinalIgnoreCase)))
            {
                return reason;
            }
        }

        return null;
    }
}
