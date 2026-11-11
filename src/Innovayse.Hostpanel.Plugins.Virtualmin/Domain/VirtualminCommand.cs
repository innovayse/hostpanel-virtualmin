using Innovayse.Hostpanel.Plugins.Virtualmin.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Domain;

/// <summary>One remote API call: the program and its arguments.</summary>
/// <param name="Program">The program to run.</param>
/// <param name="Parameters">The arguments, in the order they are sent.</param>
internal sealed record VirtualminCommand(VirtualminProgram Program, IReadOnlyList<VirtualminParameter> Parameters);
