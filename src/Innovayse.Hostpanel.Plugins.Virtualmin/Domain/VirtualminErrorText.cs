using System.Text;
using Hostpanel.Sdk.Plugins.Diagnostics;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Domain;

/// <summary>
/// Cleans the panel's error text of everything the plugin itself sent, so no later step mistakes an echoed value for
/// the panel's own words (a domain called <c>mypassword.com</c> is not a password refusal) and no log line carries a
/// password or a stray control character. The one place that does this: classification and logging both use it.
/// </summary>
internal static class VirtualminErrorText
{
    /// <summary>What replaces a value of the call that the panel echoed back.</summary>
    public const string ValuePlaceholder = "<value>";

    /// <summary>
    /// Replaces every value of the call in the text, longest first so a short value cannot split a longer one, then
    /// turns control characters into spaces. A secret is replaced wherever it occurs; any other value only as a whole
    /// token, so a one-letter user name does not turn the panel's words into noise.
    /// </summary>
    /// <param name="error">The panel's error text, or <see langword="null"/>.</param>
    /// <param name="command">The call the text answers.</param>
    /// <returns>The cleaned text; empty when the panel gave none.</returns>
    public static string Scrub(string? error, VirtualminCommand command)
    {
        if (string.IsNullOrWhiteSpace(error))
        {
            return string.Empty;
        }

        var text = error;
        var values = command.Parameters
            .Where(parameter => !string.IsNullOrEmpty(parameter.Value))
            .OrderByDescending(parameter => parameter.Value?.Length ?? 0);
        foreach (var parameter in values)
        {
            var value = parameter.Value ?? string.Empty;
            text = parameter.IsSecret
                ? text.Replace(value, SecretMask.Text, StringComparison.OrdinalIgnoreCase)
                : ReplaceWholeToken(text, value);
        }

        return new string(text.Select(c => char.IsControl(c) ? ' ' : c).ToArray());
    }

    /// <summary>Replaces each occurrence of a value that is not part of a longer word.</summary>
    /// <param name="text">The text to clean.</param>
    /// <param name="value">The value to replace, compared without regard to case.</param>
    /// <returns>The text with the whole-token occurrences replaced.</returns>
    private static string ReplaceWholeToken(string text, string value)
    {
        var result = new StringBuilder();
        var position = 0;
        while (position < text.Length)
        {
            var found = text.IndexOf(value, position, StringComparison.OrdinalIgnoreCase);
            if (found < 0)
            {
                break;
            }

            var end = found + value.Length;
            var startsWord = found > 0 && char.IsLetterOrDigit(text[found - 1]);
            var endsWord = end < text.Length && char.IsLetterOrDigit(text[end]);
            result.Append(text, position, found - position);
            result.Append(startsWord || endsWord ? text.Substring(found, value.Length) : ValuePlaceholder);
            position = end;
        }

        result.Append(text, position, text.Length - position);
        return result.ToString();
    }
}
