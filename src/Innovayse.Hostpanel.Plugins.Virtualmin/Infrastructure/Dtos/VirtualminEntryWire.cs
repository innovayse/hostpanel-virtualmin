using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Infrastructure.Dtos;

/// <summary>
/// One block of a multi-line list answer as the panel's JSON spells it. It never leaves Infrastructure.
/// </summary>
/// <param name="Name">The block's name: a domain name for a server, a plan name for a plan.</param>
/// <param name="Values">
/// The labelled values of the block; each label maps to a list because a label can repeat; the types allow the nulls a
/// malformed answer can hold.
/// </param>
internal sealed record VirtualminEntryWire(
    [property: JsonPropertyName("name")] string? Name,
    [property: JsonPropertyName("values")] IReadOnlyDictionary<string, IReadOnlyList<string?>?>? Values);
