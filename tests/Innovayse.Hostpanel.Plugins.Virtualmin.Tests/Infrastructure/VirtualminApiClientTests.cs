using System.Net;
using System.Text;
using Innovayse.Hostpanel.Plugins.Virtualmin.Domain;
using Innovayse.Hostpanel.Plugins.Virtualmin.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Virtualmin.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Virtualmin.Infrastructure;
using Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Support;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Infrastructure;

/// <summary>The API client against the fake panel: the shape of a request, the reading of an answer, and what a failure reveals.</summary>
public sealed class VirtualminApiClientTests
{
    /// <summary>The fake panel.</summary>
    private readonly FakeVirtualminPanel _panel = new();

    /// <summary>Collects the log lines the client writes.</summary>
    private readonly RecordingLoggerFactory _logs = new();

    /// <summary>The endpoint of the fake panel with the right credentials.</summary>
    private readonly VirtualminEndpoint _endpoint = new(new Uri("https://panel.example.test:10000/"), FakeVirtualminPanel.AdminUser, FakeVirtualminPanel.AdminPassword);

    /// <summary>Builds the client under test over the fake panel.</summary>
    /// <returns>The client.</returns>
    private VirtualminApiClient Client()
    {
        return new VirtualminApiClient(new FakePanelTransport(_panel), _logs.CreateLogger<VirtualminApiClient>());
    }

    /// <summary>A call is one form POST to the remote program path, with basic authentication, JSON switched on and nothing in the address.</summary>
    [Fact]
    public async Task SendAsync_AnyCall_PostsAFormWithBasicAuthenticationAndNoQuery()
    {
        await Client().SendAsync(_endpoint, VirtualminCommands.ListTopLevelDomains(), CancellationToken.None);

        var request = Assert.Single(_panel.Requests);
        var expectedCredentials = Convert.ToBase64String(Encoding.UTF8.GetBytes(FakeVirtualminPanel.AdminUser + ":" + FakeVirtualminPanel.AdminPassword));
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("https", request.Scheme);
        Assert.Equal("panel.example.test", request.Host);
        Assert.Equal(10000, request.Port);
        Assert.Equal("/virtual-server/remote.cgi", request.Path);
        Assert.Equal(string.Empty, request.Query);
        Assert.Equal("Basic " + expectedCredentials, request.Authorization);
        Assert.Equal("list-domains", request.Form["program"]);
        Assert.Equal("1", request.Form["json"]);
        Assert.Equal(string.Empty, request.Form["multiline"]);
        Assert.Equal(string.Empty, request.Form["toplevel"]);
    }

    /// <summary>A value with characters that mean something in a form reaches the panel exactly as written.</summary>
    [Fact]
    public async Task SendAsync_ValueWithFormCharacters_ArrivesUnchanged()
    {
        _panel.AddAccount("example.test", "exampleuser");

        await Client().SendAsync(_endpoint, VirtualminCommands.DisableDomain("example.test", "late & unpaid = 100% +more"), CancellationToken.None);

        Assert.Equal("late & unpaid = 100% +more", _panel.Requests.Single().Form["why"]);
    }

    /// <summary>The entries of a multi-line answer are read with their names and labelled values.</summary>
    [Fact]
    public async Task SendAsync_ListWithMatch_ReturnsTheEntries()
    {
        _panel.AddAccount("example.test", "exampleuser", "Pro");

        var reply = await Client().SendAsync(_endpoint, VirtualminCommands.FindDomain("example.test"), CancellationToken.None);

        Assert.True(reply.Succeeded);
        var entry = Assert.Single(reply.Entries);
        Assert.Equal("example.test", entry.Name);
        Assert.Equal("Pro", entry.First("plan"));
    }

    /// <summary>An unfiltered list of nothing is a successful empty list.</summary>
    [Fact]
    public async Task SendAsync_ListOfNothing_ReturnsNoEntries()
    {
        var reply = await Client().SendAsync(_endpoint, VirtualminCommands.ListTopLevelDomains(), CancellationToken.None);

        Assert.True(reply.Succeeded);
        Assert.Empty(reply.Entries);
    }

    /// <summary>A list answer with no data member at all also reads as a successful empty list.</summary>
    [Fact]
    public async Task SendAsync_ListWithoutADataMember_ReturnsNoEntries()
    {
        _panel.ForcedBody = """{"status":"success"}""";

        var reply = await Client().SendAsync(_endpoint, VirtualminCommands.ListTopLevelDomains(), CancellationToken.None);

        Assert.True(reply.Succeeded);
        Assert.Empty(reply.Entries);
    }

    /// <summary>A domain filter that matches nothing fails with the panel's own sentence, as the panel's source does, and is a failed reply, not an exception.</summary>
    [Fact]
    public async Task SendAsync_DomainFilterWithoutMatch_ReturnsTheMissingDomainFailure()
    {
        var reply = await Client().SendAsync(_endpoint, VirtualminCommands.FindDomain("none.test"), CancellationToken.None);

        Assert.False(reply.Succeeded);
        Assert.True(VirtualminNoMatch.IsNoDomain(reply.Error, "none.test"));
    }

    /// <summary>A call the panel refuses is a failed reply carrying the panel's text, not an exception.</summary>
    [Fact]
    public async Task SendAsync_RefusedCall_ReturnsAFailedReply()
    {
        var reply = await Client().SendAsync(_endpoint, VirtualminCommands.EnableDomain("none.test"), CancellationToken.None);

        Assert.False(reply.Succeeded);
        Assert.Contains("does not exist", reply.Error, StringComparison.Ordinal);
        Assert.Empty(reply.Entries);
    }

    /// <summary>A rejected credential, whichever of the two statuses the panel uses, is an access-denied exception.</summary>
    /// <param name="status">The HTTP status the panel answers.</param>
    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task SendAsync_RejectedCredentials_ThrowsAccessDenied(HttpStatusCode status)
    {
        _panel.ForcedStatus = status;

        var thrown = await Assert.ThrowsAsync<VirtualminAccessDeniedException>(
            () => Client().SendAsync(_endpoint, VirtualminCommands.ListPlans(), CancellationToken.None));

        Assert.Contains(((int)status).ToString(), thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>A server error is a panel exception that names the program and the status, and never the body.</summary>
    [Fact]
    public async Task SendAsync_ServerError_ThrowsWithoutTheBody()
    {
        _panel.ForcedStatus = HttpStatusCode.InternalServerError;
        _panel.ForcedBody = "internal detail for exampleuser";

        var thrown = await Assert.ThrowsAsync<VirtualminPanelException>(
            () => Client().SendAsync(_endpoint, VirtualminCommands.ListPlans(), CancellationToken.None));

        Assert.Contains("500", thrown.Message, StringComparison.Ordinal);
        Assert.Contains(nameof(VirtualminProgram.ListPlans), thrown.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("exampleuser", thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>Bodies that are not the remote API's JSON are panel exceptions that do not repeat the body.</summary>
    /// <param name="body">The body the panel answers with.</param>
    [Theory]
    [InlineData("<html>login page for exampleuser</html>")]
    [InlineData("null")]
    [InlineData("{\"status\":\"maybe\"}")]
    [InlineData("{}")]
    [InlineData("""{"status":"error","error":"exampleuser may not do that"}""")]
    public async Task SendAsync_BodyThatIsNotTheRemoteApi_ThrowsWithoutTheBody(string body)
    {
        _panel.ForcedBody = body;

        var thrown = await Assert.ThrowsAsync<VirtualminPanelException>(
            () => Client().SendAsync(_endpoint, VirtualminCommands.ListPlans(), CancellationToken.None));

        Assert.DoesNotContain("exampleuser", thrown.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("maybe", thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>A listing with a null item, a null value list or a null value is a panel exception, not a null reference failure.</summary>
    /// <param name="body">The malformed body.</param>
    [Theory]
    [InlineData("""{"status":"success","data":[null]}""")]
    [InlineData("""{"status":"success","data":[{"name":"a.test","values":{"plan":null}}]}""")]
    [InlineData("""{"status":"success","data":[{"name":"a.test","values":{"plan":[null]}}]}""")]
    public async Task SendAsync_ListingWithNulls_ThrowsAPanelException(string body)
    {
        _panel.ForcedBody = body;

        await Assert.ThrowsAsync<VirtualminPanelException>(
            () => Client().SendAsync(_endpoint, VirtualminCommands.ListTopLevelDomains(), CancellationToken.None));
    }

    /// <summary>A top-level line that is a plain label and value, with no block of values, is skipped.</summary>
    [Fact]
    public async Task SendAsync_PlainLabelLineInAListing_IsSkipped()
    {
        _panel.ForcedBody = """{"status":"success","data":[{"name":"Total","value":"1"},{"name":"a.test","values":{"plan":["Basic"]}}]}""";

        var reply = await Client().SendAsync(_endpoint, VirtualminCommands.ListTopLevelDomains(), CancellationToken.None);

        Assert.Equal("a.test", Assert.Single(reply.Entries).Name);
    }

    /// <summary>The panel's text is masked before it is cut, so a password that straddles the cut leaves no part of itself in the log.</summary>
    [Fact]
    public async Task SendAsync_EchoedPasswordAtTheCut_IsMaskedBeforeTruncation()
    {
        _panel.AddAccount("example.test", "exampleuser");
        _panel.RefuseWritesWith = new string('x', 295) + " pw-echoed-1 and more text";

        await Client().SendAsync(_endpoint, VirtualminCommands.ChangePassword("example.test", "pw-echoed-1"), CancellationToken.None);

        Assert.DoesNotContain(_logs.Lines, line => line.Contains("pw-e", StringComparison.Ordinal));
        Assert.Contains(_logs.Lines, line => line.Contains("***", StringComparison.Ordinal));
    }

    /// <summary>Control characters of the panel's text, line breaks included, never reach a log line.</summary>
    [Fact]
    public async Task SendAsync_RefusalWithLineBreaks_IsLoggedOnOneLine()
    {
        _panel.AddAccount("example.test", "exampleuser");
        _panel.RefuseWritesWith = "first line\nsecond line\u0007";

        await Client().SendAsync(_endpoint, VirtualminCommands.ChangePassword("example.test", "pw-echoed-1"), CancellationToken.None);

        var line = Assert.Single(_logs.Lines);
        Assert.Contains("first line second line", line, StringComparison.Ordinal);
        Assert.DoesNotContain('\n', line);
        Assert.DoesNotContain('\u0007', line);
    }

    /// <summary>An answer longer than the limit is refused instead of being read into memory.</summary>
    [Fact]
    public async Task SendAsync_AnswerOverTheLimit_Throws()
    {
        _panel.ForcedBody = new string(' ', (16 * 1024 * 1024) + 1);

        await Assert.ThrowsAsync<VirtualminPanelException>(
            () => Client().SendAsync(_endpoint, VirtualminCommands.ListPlans(), CancellationToken.None));
    }

    /// <summary>A panel that cannot be reached surfaces as the transport's own exception, because the outcome is unknown.</summary>
    [Fact]
    public async Task SendAsync_PanelOffline_PropagatesTheConnectionFailure()
    {
        _panel.Offline = true;

        await Assert.ThrowsAsync<HttpRequestException>(
            () => Client().SendAsync(_endpoint, VirtualminCommands.ListPlans(), CancellationToken.None));
    }

    /// <summary>A password the panel echoes back in an error never reaches the log.</summary>
    [Fact]
    public async Task SendAsync_RefusalThatEchoesThePassword_IsLoggedMasked()
    {
        _panel.AddAccount("example.test", "exampleuser");
        _panel.RefuseWritesWith = "Cannot set the password pw-echoed-1 for the server";

        var reply = await Client().SendAsync(_endpoint, VirtualminCommands.ChangePassword("example.test", "pw-echoed-1"), CancellationToken.None);

        Assert.False(reply.Succeeded);
        Assert.DoesNotContain(_logs.Lines, line => line.Contains("pw-echoed-1", StringComparison.Ordinal));
        Assert.Contains(_logs.Lines, line => line.Contains("***", StringComparison.Ordinal));
    }

    /// <summary>Every program has its own wire name, and the names are the remote API's.</summary>
    /// <param name="programValue">The numeric value of the program.</param>
    /// <param name="name">The wire name.</param>
    [Theory]
    [InlineData(1, "create-domain")]
    [InlineData(2, "disable-domain")]
    [InlineData(3, "enable-domain")]
    [InlineData(4, "delete-domain")]
    [InlineData(5, "modify-domain")]
    [InlineData(6, "list-domains")]
    [InlineData(7, "list-plans")]
    public void NameOf_EachProgram_IsItsWireName(int programValue, string name)
    {
        Assert.Equal(name, VirtualminProgramNames.NameOf((VirtualminProgram)programValue));
    }

    /// <summary>No defined program is left without a wire name.</summary>
    [Fact]
    public void NameOf_EveryDefinedProgram_HasAName()
    {
        var names = Enum.GetValues<VirtualminProgram>().Select(VirtualminProgramNames.NameOf).ToList();

        Assert.Equal(names.Count, names.Distinct().Count());
    }

    /// <summary>A value that is not a defined program is refused.</summary>
    [Fact]
    public void NameOf_UndefinedProgram_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => VirtualminProgramNames.NameOf((VirtualminProgram)99));
    }
}
