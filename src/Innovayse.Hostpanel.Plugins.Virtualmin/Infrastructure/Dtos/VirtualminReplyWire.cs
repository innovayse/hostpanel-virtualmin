using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Infrastructure.Dtos;

/// <summary>The JSON the remote API answers with. It never leaves Infrastructure.</summary>
/// <param name="Status">The word <c>success</c>, <c>failure</c> or <c>error</c>.</param>
/// <param name="Error">The panel's error text of a failed call.</param>
/// <param name="Data">
/// The blocks of a multi-line list answer; missing for any other call and for a list that matched nothing.
/// </param>
/// <param name="Output">The text a call that prints plain text answered with; missing for a call that prints none.</param>
internal sealed record VirtualminReplyWire(
    [property: JsonPropertyName("status")] string? Status,
    [property: JsonPropertyName("error")] string? Error,
    [property: JsonPropertyName("data")] IReadOnlyList<VirtualminEntryWire?>? Data,
    [property: JsonPropertyName("output")] string? Output = null);
