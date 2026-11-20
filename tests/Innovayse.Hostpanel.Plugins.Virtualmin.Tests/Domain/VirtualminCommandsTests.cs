using Innovayse.Hostpanel.Plugins.Virtualmin.Domain;
using Innovayse.Hostpanel.Plugins.Virtualmin.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Domain;

/// <summary>The calls the plugin makes: their programs, their arguments, and that a secret is never printed.</summary>
public sealed class VirtualminCommandsTests
{
    /// <summary>Finds an argument of a call by name.</summary>
    /// <param name="command">The call.</param>
    /// <param name="name">The argument name.</param>
    /// <returns>The argument, or <see langword="null"/> when the call has none by that name.</returns>
    private static VirtualminParameter? Argument(VirtualminCommand command, string name)
    {
        return command.Parameters.FirstOrDefault(parameter => parameter.Name == name);
    }

    /// <summary>
    /// A create names the domain, user, password and plan, takes the plan's limits and default features, and sends the
    /// optional parts only when given.
    /// </summary>
    [Fact]
    public void CreateDomain_WithEmailAndDescription_CarriesEveryArgument()
    {
        var command = VirtualminCommands.CreateDomain(
            "example.test",
            "exampleuser",
            "pw-1-secret",
            "Basic",
            "owner@example.test",
            "Example Owner");

        Assert.Equal(VirtualminProgram.CreateDomain, command.Program);
        Assert.Equal("example.test", Argument(command, "domain")?.Value);
        Assert.Equal("exampleuser", Argument(command, "user")?.Value);
        Assert.Equal("pw-1-secret", Argument(command, "pass")?.Value);
        Assert.Equal("Basic", Argument(command, "plan")?.Value);
        Assert.Equal("owner@example.test", Argument(command, "email")?.Value);
        Assert.Equal("Example Owner", Argument(command, "desc")?.Value);
        Assert.NotNull(Argument(command, "limits-from-plan"));
        Assert.NotNull(Argument(command, "default-features"));
        Assert.Null(Argument(command, "default-features")?.Value);
    }

    /// <summary>A create without an e-mail address or a description sends neither argument.</summary>
    [Fact]
    public void CreateDomain_WithoutOptionalParts_LeavesThemOut()
    {
        var command = VirtualminCommands.CreateDomain("example.test", "exampleuser", "pw-1-secret", "Basic", null, " ");

        Assert.Null(Argument(command, "email"));
        Assert.Null(Argument(command, "desc"));
    }

    /// <summary>A disable carries the reason when there is one and leaves it out when blank.</summary>
    [Fact]
    public void DisableDomain_Reason_IsSentOnlyWhenGiven()
    {
        Assert.Equal("overdue", Argument(VirtualminCommands.DisableDomain("example.test", "overdue"), "why")?.Value);
        Assert.Null(Argument(VirtualminCommands.DisableDomain("example.test", string.Empty), "why"));
    }

    /// <summary>The package change uses the argument that also applies the plan's limits.</summary>
    [Fact]
    public void ChangePlan_NewPlan_AppliesThePlan()
    {
        var command = VirtualminCommands.ChangePlan("example.test", "Pro");

        Assert.Equal(VirtualminProgram.ModifyDomain, command.Program);
        Assert.Equal("Pro", Argument(command, "apply-plan")?.Value);
    }

    /// <summary>Each list call asks for details, and the lookups narrow by domain or user.</summary>
    [Fact]
    public void ListCalls_AnyLookup_AskForDetailsAndNarrowTheList()
    {
        Assert.NotNull(Argument(VirtualminCommands.FindDomain("example.test"), "multiline"));
        Assert.NotNull(Argument(VirtualminCommands.FindDomainsOfUser("exampleuser"), "toplevel"));
        Assert.Equal("example.test", Argument(VirtualminCommands.FindDomain("example.test"), "domain")?.Value);
        Assert.Equal("exampleuser", Argument(VirtualminCommands.FindDomainsOfUser("exampleuser"), "user")?.Value);
        Assert.NotNull(Argument(VirtualminCommands.FindDomainsOfUser("exampleuser"), "toplevel"));
        Assert.Equal(VirtualminProgram.ListPlans, VirtualminCommands.ListPlans().Program);
    }

    /// <summary>
    /// A password argument and the endpoint print masked, so no log line built from them shows the password.
    /// </summary>
    [Fact]
    public void ToString_SecretValues_ArePrintedMasked()
    {
        var create = VirtualminCommands.CreateDomain("example.test", "exampleuser", "pw-1-secret", "Basic", null, null);
        var change = VirtualminCommands.ChangePassword("example.test", "pw-2-secret");
        var endpoint = new VirtualminEndpoint(
            new Uri("https://panel.example.test:10000/"),
            "panel-admin",
            "panel-secret-9",
            PluginHarness.ServerWith("panel-admin", "panel-secret-9", null));
        var createPassword = create.Parameters.Single(parameter => parameter.Name == "pass");
        var changePassword = change.Parameters.Single(parameter => parameter.Name == "pass");

        Assert.DoesNotContain("pw-1-secret", createPassword.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("pw-2-secret", changePassword.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("panel-secret-9", endpoint.ToString(), StringComparison.Ordinal);
        Assert.Contains("***", endpoint.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    /// A line break in the reason or the description would become a separate argument at the panel, so control
    /// characters are replaced with spaces.
    /// </summary>
    [Fact]
    public void FreeTexts_ControlCharacters_AreReplacedBeforeSending()
    {
        var disable = VirtualminCommands.DisableDomain("example.test", "late\n--pass x\tnow");
        var create = VirtualminCommands.CreateDomain(
            "example.test",
            "exampleuser",
            "pw-1-secret",
            "Basic",
            null,
            "Name\r\n--domain evil.test");

        Assert.Equal("late --pass x now", Argument(disable, "why")?.Value);
        Assert.Equal("Name  --domain evil.test", Argument(create, "desc")?.Value);
    }

    /// <summary>A reason that is only control characters is left out.</summary>
    [Fact]
    public void DisableDomain_ReasonOfOnlyControlCharacters_IsLeftOut()
    {
        Assert.Null(Argument(VirtualminCommands.DisableDomain("example.test", "\n\t"), "why"));
    }

    /// <summary>The names call asks for names only and only for top-level servers, with no details.</summary>
    [Fact]
    public void ListTopLevelNames_AsksForNamesOnly()
    {
        var command = VirtualminCommands.ListTopLevelNames();

        Assert.Equal(VirtualminProgram.ListDomains, command.Program);
        Assert.NotNull(Argument(command, "name-only"));
        Assert.NotNull(Argument(command, "toplevel"));
        Assert.Null(Argument(command, "multiline"));
    }

    /// <summary>A call for several servers repeats the domain argument once for each, in order, with details.</summary>
    [Fact]
    public void FindDomains_SeveralNames_RepeatsTheDomainArgument()
    {
        var command = VirtualminCommands.FindDomains(["a.test", "b.test"]);

        Assert.NotNull(Argument(command, "multiline"));
        Assert.Equal(
            new[] { "a.test", "b.test" },
            command.Parameters.Where(parameter => parameter.Name == "domain").Select(parameter => parameter.Value));
    }

    /// <summary>The login link call names the domain and nothing else.</summary>
    [Fact]
    public void CreateLoginLink_NamesTheDomain()
    {
        var command = VirtualminCommands.CreateLoginLink("example.test");

        Assert.Equal(VirtualminProgram.CreateLoginLink, command.Program);
        Assert.Equal("example.test", Assert.Single(command.Parameters).Value);
    }

    /// <summary>The info call asks for the host section only.</summary>
    [Fact]
    public void PanelInfo_AsksForTheHostSection()
    {
        var command = VirtualminCommands.PanelInfo();

        Assert.Equal(VirtualminProgram.Info, command.Program);
        Assert.Equal("host", Argument(command, "search")?.Value);
    }
}
