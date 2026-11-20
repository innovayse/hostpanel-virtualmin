namespace Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Support;

/// <summary>One request the plugin sent to the fake panel, captured for assertions.</summary>
/// <param name="Method">The HTTP method.</param>
/// <param name="Scheme">The address scheme, <c>https</c> or <c>http</c>.</param>
/// <param name="Host">The host the request was addressed to.</param>
/// <param name="Port">The port the request was addressed to.</param>
/// <param name="Path">The absolute path of the request, without the query.</param>
/// <param name="Query">The query part of the address; empty when there is none.</param>
/// <param name="Authorization">
/// The whole <c>Authorization</c> header, or <see langword="null"/> when there was none.
/// </param>
/// <param name="Form">The form fields of the body, names and values decoded; of a repeated name the last value.</param>
/// <param name="Fields">Every form field of the body in the order sent, a repeated name included.</param>
internal sealed record RecordedRequest(
    HttpMethod Method,
    string Scheme,
    string Host,
    int Port,
    string Path,
    string Query,
    string? Authorization,
    IReadOnlyDictionary<string, string> Form,
    IReadOnlyList<KeyValuePair<string, string>> Fields)
{
    /// <summary>Gets the program the request asked the panel to run; empty when the request names none.</summary>
    public string Program => Form.TryGetValue("program", out var program) ? program : string.Empty;
}
