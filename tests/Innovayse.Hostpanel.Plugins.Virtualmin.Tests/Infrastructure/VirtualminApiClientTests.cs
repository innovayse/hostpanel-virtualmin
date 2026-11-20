using System.Net;
using System.Text;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Virtualmin.Domain;
using Innovayse.Hostpanel.Plugins.Virtualmin.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Virtualmin.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Virtualmin.Infrastructure;
using Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Support;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Infrastructure;

/// <summary>
/// The API client against the fake panel: the shape of a request, the reading of an answer, and what a failure reveals.
/// </summary>
public sealed class VirtualminApiClientTests
{
    /// <summary>The fake panel.</summary>
    private readonly FakeVirtualminPanel _panel = new();

    /// <summary>The transport the client creates its HTTP clients through.</summary>
    private readonly FakePanelTransport _transport;

    /// <summary>The clock the client's body deadline runs on; a test moves it to make the deadline pass.</summary>
    private readonly FakeTimeProvider _clock = new();

    /// <summary>Collects the log lines the client writes.</summary>
    private readonly RecordingLoggerFactory _logs = new();

    /// <summary>The endpoint of the fake panel with the right credentials.</summary>
    private readonly VirtualminEndpoint _endpoint = new(
        new Uri("https://panel.example.test:10000/"),
        FakeVirtualminPanel.AdminUser,
        FakeVirtualminPanel.AdminPassword,
        PluginHarness.ServerWith(FakeVirtualminPanel.AdminUser, FakeVirtualminPanel.AdminPassword, null));

    /// <summary>Initializes the test: the transport over the fake panel.</summary>
    public VirtualminApiClientTests()
    {
        _transport = new FakePanelTransport(_panel);
    }

    /// <summary>
    /// A call is one form POST to the remote program path, with basic authentication, JSON switched on and nothing in
    /// the address.
    /// </summary>
    [Fact]
    public async Task SendAsync_AnyCall_PostsAFormWithBasicAuthenticationAndNoQuery()
    {
        await Client().SendAsync(_endpoint, VirtualminCommands.ListTopLevelNames(), CancellationToken.None);

        var request = Assert.Single(_panel.Requests);
        var credentials = FakeVirtualminPanel.AdminUser + ":" + FakeVirtualminPanel.AdminPassword;
        var expectedCredentials = Convert.ToBase64String(Encoding.UTF8.GetBytes(credentials));
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("https", request.Scheme);
        Assert.Equal("panel.example.test", request.Host);
        Assert.Equal(10000, request.Port);
        Assert.Equal("/virtual-server/remote.cgi", request.Path);
        Assert.Equal(string.Empty, request.Query);
        Assert.Equal("Basic " + expectedCredentials, request.Authorization);
        Assert.Equal("list-domains", request.Form["program"]);
        Assert.Equal("1", request.Form["json"]);
        Assert.Equal(string.Empty, request.Form["name-only"]);
        Assert.Equal(string.Empty, request.Form["toplevel"]);
    }

    /// <summary>The HTTP client the transport hands out is disposed once the call is over.</summary>
    [Fact]
    public async Task SendAsync_AnyCall_DisposesTheClientItUsed()
    {
        await Client().SendAsync(_endpoint, VirtualminCommands.ListPlans(), CancellationToken.None);

        var client = Assert.Single(_transport.Clients);
        await Assert.ThrowsAsync<ObjectDisposedException>(
            async () => await client.GetAsync("https://panel.example.test/", CancellationToken.None));
    }

    /// <summary>A value with characters that mean something in a form reaches the panel exactly as written.</summary>
    [Fact]
    public async Task SendAsync_ValueWithFormCharacters_ArrivesUnchanged()
    {
        _panel.AddAccount("example.test", "exampleuser");
        var command = VirtualminCommands.DisableDomain("example.test", "late & unpaid = 100% +more");

        await Client().SendAsync(_endpoint, command, CancellationToken.None);

        Assert.Equal("late & unpaid = 100% +more", _panel.Requests.Single().Form["why"]);
    }

    /// <summary>The entries of a multi-line answer are read with their names and labelled values.</summary>
    [Fact]
    public async Task SendAsync_ListWithMatch_ReturnsTheEntries()
    {
        _panel.AddAccount("example.test", "exampleuser", "Pro");

        var command = VirtualminCommands.FindDomain("example.test");

        var reply = await Client().SendAsync(_endpoint, command, CancellationToken.None);

        Assert.True(reply.Succeeded);
        var entry = Assert.Single(reply.Entries);
        Assert.Equal("example.test", entry.Name);
        Assert.Equal("Pro", entry.First("plan"));
    }

    /// <summary>An unfiltered list of nothing is a successful empty list.</summary>
    [Fact]
    public async Task SendAsync_ListOfNothing_ReturnsNoEntries()
    {
        var command = VirtualminCommands.ListTopLevelNames();

        var reply = await Client().SendAsync(_endpoint, command, CancellationToken.None);

        Assert.True(reply.Succeeded);
        Assert.Empty(reply.Entries);
    }

    /// <summary>A list answer with no data member at all also reads as a successful empty list.</summary>
    [Fact]
    public async Task SendAsync_ListWithoutADataMember_ReturnsNoEntries()
    {
        _panel.ForcedBody = """{"status":"success"}""";

        var command = VirtualminCommands.ListTopLevelNames();

        var reply = await Client().SendAsync(_endpoint, command, CancellationToken.None);

        Assert.True(reply.Succeeded);
        Assert.Empty(reply.Entries);
    }

    /// <summary>
    /// A domain filter that matches nothing fails with the panel's own sentence, as the panel's source does, and is a
    /// failed reply, not an exception.
    /// </summary>
    [Fact]
    public async Task SendAsync_DomainFilterWithoutMatch_ReturnsTheMissingDomainFailure()
    {
        var command = VirtualminCommands.FindDomain("none.test");

        var reply = await Client().SendAsync(_endpoint, command, CancellationToken.None);

        Assert.False(reply.Succeeded);
        Assert.True(VirtualminNoMatch.IsNoDomain(reply.Error, "none.test"));
    }

    /// <summary>A call the panel refuses is a failed reply carrying the panel's text, not an exception.</summary>
    [Fact]
    public async Task SendAsync_RefusedCall_ReturnsAFailedReply()
    {
        var command = VirtualminCommands.EnableDomain("none.test");

        var reply = await Client().SendAsync(_endpoint, command, CancellationToken.None);

        Assert.False(reply.Succeeded);
        Assert.Contains("does not exist", reply.Error, StringComparison.Ordinal);
        Assert.Empty(reply.Entries);
    }

    /// <summary>
    /// A rejected credential, whichever of the two statuses the panel uses, is a panel exception of the credentials
    /// kind that names the status.
    /// </summary>
    /// <param name="status">The HTTP status the panel answers.</param>
    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task SendAsync_RejectedCredentials_ThrowsCredentialsRejected(HttpStatusCode status)
    {
        _panel.ForcedStatus = status;

        var thrown = await Assert.ThrowsAsync<VirtualminPanelException>(
            () => Client().SendAsync(_endpoint, VirtualminCommands.ListPlans(), CancellationToken.None));

        Assert.Equal(VirtualminFailureKind.CredentialsRejected, thrown.Kind);
        Assert.Contains(((int)status).ToString(), thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// HTTP 200 with the status word <c>error</c> and the permission sentence of the remote program is the one answer
    /// that means the user signed in but may not run remote commands.
    /// </summary>
    [Fact]
    public async Task SendAsync_RemoteCommandsDenied_ThrowsAccessDenied()
    {
        _panel.DenyRemoteCommands = true;

        var thrown = await Assert.ThrowsAsync<VirtualminPanelException>(
            () => Client().SendAsync(_endpoint, VirtualminCommands.ListPlans(), CancellationToken.None));

        Assert.Equal(VirtualminFailureKind.AccessDenied, thrown.Kind);
    }

    /// <summary>
    /// A server error is a panel exception that names the program and the status, and never the body.
    /// </summary>
    [Fact]
    public async Task SendAsync_ServerError_ThrowsWithoutTheBody()
    {
        _panel.ForcedStatus = HttpStatusCode.InternalServerError;
        _panel.ForcedBody = "internal detail for exampleuser";

        var thrown = await Assert.ThrowsAsync<VirtualminPanelException>(
            () => Client().SendAsync(_endpoint, VirtualminCommands.ListPlans(), CancellationToken.None));

        Assert.Equal(VirtualminFailureKind.UnexpectedStatus, thrown.Kind);
        Assert.Contains("500", thrown.Message, StringComparison.Ordinal);
        Assert.Contains(nameof(VirtualminProgram.ListPlans), thrown.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("exampleuser", thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Bodies that are not the remote API's JSON, and an <c>error</c> status that is not the permission sentence, are
    /// malformed-answer exceptions that do not repeat the body.
    /// </summary>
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

        Assert.Equal(VirtualminFailureKind.MalformedAnswer, thrown.Kind);
        Assert.DoesNotContain("exampleuser", thrown.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("maybe", thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// A listing with a null item, a null value list, a null value, a plain label line, an unnamed block or a block
    /// with no values is a panel exception, never a skipped line and never a null reference failure.
    /// </summary>
    /// <param name="body">The malformed body.</param>
    [Theory]
    [InlineData("""{"status":"success","data":[null]}""")]
    [InlineData("""{"status":"success","data":[{"name":"a.test","values":{"plan":null}}]}""")]
    [InlineData("""{"status":"success","data":[{"name":"a.test","values":{"plan":[null]}}]}""")]
    [InlineData("""{"status":"success","data":[{"name":"Total","value":"1"}]}""")]
    [InlineData("""{"status":"success","data":[{"name":"","values":{"plan":["Basic"]}}]}""")]
    [InlineData("""{"status":"success","data":[{"values":{"plan":["Basic"]}}]}""")]
    public async Task SendAsync_MalformedListing_ThrowsAPanelException(string body)
    {
        _panel.ForcedBody = body;

        var thrown = await Assert.ThrowsAsync<VirtualminPanelException>(
            () => Client().SendAsync(_endpoint, VirtualminCommands.ListTopLevelNames(), CancellationToken.None));

        Assert.Equal(VirtualminFailureKind.MalformedAnswer, thrown.Kind);
    }

    /// <summary>
    /// The panel's text is masked before it is cut, so a password that straddles the cut leaves no part of itself in
    /// the log.
    /// </summary>
    [Fact]
    public async Task SendAsync_EchoedPasswordAtTheCut_IsMaskedBeforeTruncation()
    {
        _panel.AddAccount("example.test", "exampleuser");
        _panel.RefuseWritesWith = new string('x', 295) + " pw-echoed-1 and more text";
        var command = VirtualminCommands.ChangePassword("example.test", "pw-echoed-1");

        await Client().SendAsync(_endpoint, command, CancellationToken.None);

        Assert.DoesNotContain(_logs.Lines, line => line.Contains("pw-e", StringComparison.Ordinal));
        Assert.Contains(_logs.Lines, line => line.Contains("***", StringComparison.Ordinal));
    }

    /// <summary>Control characters of the panel's text, line breaks included, never reach a log line.</summary>
    [Fact]
    public async Task SendAsync_RefusalWithLineBreaks_IsLoggedOnOneLine()
    {
        _panel.AddAccount("example.test", "exampleuser");
        _panel.RefuseWritesWith = "first line\nsecond line\u0007";
        var command = VirtualminCommands.ChangePassword("example.test", "pw-echoed-1");

        await Client().SendAsync(_endpoint, command, CancellationToken.None);

        var line = Assert.Single(_logs.Lines);
        Assert.Contains("first line second line", line, StringComparison.Ordinal);
        Assert.DoesNotContain('\n', line);
        Assert.DoesNotContain('\u0007', line);
    }

    /// <summary>
    /// An answer that declares a length over the limit is refused before a single byte of it is read: the body here
    /// would never deliver one, so reading it would hang the test.
    /// </summary>
    [Fact]
    public async Task SendAsync_DeclaredLengthOverTheLimit_ThrowsWithoutReading()
    {
        _panel.ForcedStream = new ScriptedBodyStream(0, stallAtEnd: true);
        _panel.ForcedContentLength = VirtualminApiClient.MaxResponseBytes + 1L;

        var thrown = await Assert.ThrowsAsync<VirtualminPanelException>(
            () => Client().SendAsync(_endpoint, VirtualminCommands.ListPlans(), CancellationToken.None));

        Assert.Equal(VirtualminFailureKind.ResponseTooLarge, thrown.Kind);
    }

    /// <summary>
    /// An answer that declares no length but delivers more than the limit is refused while it is read, instead of being
    /// held in memory.
    /// </summary>
    [Fact]
    public async Task SendAsync_StreamedAnswerOverTheLimit_Throws()
    {
        _panel.ForcedStream = new ScriptedBodyStream(VirtualminApiClient.MaxResponseBytes + 1L, stallAtEnd: false);

        var thrown = await Assert.ThrowsAsync<VirtualminPanelException>(
            () => Client().SendAsync(_endpoint, VirtualminCommands.ListPlans(), CancellationToken.None));

        Assert.Equal(VirtualminFailureKind.ResponseTooLarge, thrown.Kind);
    }

    /// <summary>
    /// An answer of exactly the limit is read in full, so it fails only because it is not JSON, not because of its
    /// size.
    /// </summary>
    [Fact]
    public async Task SendAsync_StreamedAnswerAtTheLimit_IsReadInFull()
    {
        _panel.ForcedStream = new ScriptedBodyStream(VirtualminApiClient.MaxResponseBytes, stallAtEnd: false);

        var thrown = await Assert.ThrowsAsync<VirtualminPanelException>(
            () => Client().SendAsync(_endpoint, VirtualminCommands.ListPlans(), CancellationToken.None));

        Assert.Equal(VirtualminFailureKind.MalformedAnswer, thrown.Kind);
    }

    /// <summary>
    /// A body that stops arriving is cut off when the body deadline passes, and the failure is a panel exception of the
    /// timed-out kind, not a bare cancellation.
    /// </summary>
    [Fact]
    public async Task SendAsync_BodyThatStopsArriving_ThrowsTimedOutWhenTheDeadlinePasses()
    {
        var body = new ScriptedBodyStream(0, stallAtEnd: true);
        _panel.ForcedStream = body;
        var call = Client().SendAsync(_endpoint, VirtualminCommands.ListPlans(), CancellationToken.None);
        await body.Stalled;

        _clock.Advance(VirtualminApiClient.BodyTimeout + TimeSpan.FromSeconds(1));

        var thrown = await Assert.ThrowsAsync<VirtualminPanelException>(() => call);
        Assert.Equal(VirtualminFailureKind.TimedOut, thrown.Kind);
    }

    /// <summary>
    /// The body deadline does not fire early: a body that is still arriving just before it is not cut off, so the call
    /// is still waiting.
    /// </summary>
    [Fact]
    public async Task SendAsync_BodyBeforeTheDeadline_KeepsWaiting()
    {
        var body = new ScriptedBodyStream(0, stallAtEnd: true);
        _panel.ForcedStream = body;
        var call = Client().SendAsync(_endpoint, VirtualminCommands.ListPlans(), CancellationToken.None);
        await body.Stalled;

        _clock.Advance(VirtualminApiClient.BodyTimeout - TimeSpan.FromSeconds(1));

        Assert.False(call.IsCompleted);
        _clock.Advance(TimeSpan.FromSeconds(2));
        await Assert.ThrowsAsync<VirtualminPanelException>(() => call);
    }

    /// <summary>
    /// A caller that cancels while the body is stalled gets the cancellation back, not a timed-out failure: the
    /// deadline is only blamed when it is the deadline that fired.
    /// </summary>
    [Fact]
    public async Task SendAsync_CallerCancelsWhileTheBodyStalls_ThrowsCancellation()
    {
        using var cancel = new CancellationTokenSource();
        var body = new ScriptedBodyStream(0, stallAtEnd: true);
        _panel.ForcedStream = body;
        var call = Client().SendAsync(_endpoint, VirtualminCommands.ListPlans(), cancel.Token);
        await body.Stalled;

        await cancel.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => call);
    }

    /// <summary>
    /// A panel that cannot be reached surfaces as a transport failure with no inner exception, because the outcome is
    /// unknown and the transport's own text can name the address. Only the program and the fault's type are logged.
    /// </summary>
    [Fact]
    public async Task SendAsync_PanelOffline_ThrowsTransportFailedWithoutTheFault()
    {
        _panel.Offline = true;

        var thrown = await Assert.ThrowsAsync<VirtualminPanelException>(
            () => Client().SendAsync(_endpoint, VirtualminCommands.ListPlans(), CancellationToken.None));

        Assert.Equal(VirtualminFailureKind.TransportFailed, thrown.Kind);
        Assert.Null(thrown.InnerException);
        Assert.DoesNotContain("offline", thrown.Message, StringComparison.OrdinalIgnoreCase);
        var line = Assert.Single(_logs.Lines);
        Assert.Contains(nameof(PluginHttpFault.Transport), line, StringComparison.Ordinal);
        Assert.DoesNotContain("offline", line, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// A panel that does not send its headers in time, when the caller has not cancelled, is a timed-out failure with
    /// no status and no inner exception, not a bare cancellation. Only the program and the fault's type are logged.
    /// </summary>
    [Fact]
    public async Task SendAsync_HeadersThatNeverArrive_ThrowsTimedOutWithoutTheFault()
    {
        _panel.HeaderTimeout = true;

        var thrown = await Assert.ThrowsAsync<VirtualminPanelException>(
            () => Client().SendAsync(_endpoint, VirtualminCommands.ListPlans(), CancellationToken.None));

        Assert.Equal(VirtualminFailureKind.TimedOut, thrown.Kind);
        Assert.Contains("HTTP status none", thrown.Message, StringComparison.Ordinal);
        Assert.Null(thrown.InnerException);
        Assert.DoesNotContain("fake panel", thrown.Message, StringComparison.OrdinalIgnoreCase);
        var line = Assert.Single(_logs.Lines);
        Assert.Contains(nameof(PluginHttpFault.TimedOut), line, StringComparison.Ordinal);
        Assert.DoesNotContain("fake panel", line, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// A connection that breaks in the middle of the body is a transport failure too, not a raw
    /// <see cref="IOException"/>.
    /// </summary>
    [Fact]
    public async Task SendAsync_ConnectionBreaksInTheMiddleOfTheBody_ThrowsTransportFailed()
    {
        _panel.ForcedStream = new ScriptedBodyStream(10, stallAtEnd: false, breakAtEnd: true);

        var thrown = await Assert.ThrowsAsync<VirtualminPanelException>(
            () => Client().SendAsync(_endpoint, VirtualminCommands.ListPlans(), CancellationToken.None));

        Assert.Equal(VirtualminFailureKind.TransportFailed, thrown.Kind);
        Assert.Null(thrown.InnerException);
        var line = Assert.Single(_logs.Lines);
        Assert.Contains(nameof(PluginHttpFault.Transport), line, StringComparison.Ordinal);
        Assert.DoesNotContain("reset by the peer", line, StringComparison.Ordinal);
    }

    /// <summary>
    /// An answer that comes from another host, as after a redirect, is refused before its body is read, whatever
    /// status it carries.
    /// </summary>
    /// <param name="address">The address the answer claims to come from.</param>
    [Theory]
    [InlineData("https://other.example.test:10000/virtual-server/remote.cgi")]
    [InlineData("https://panel.example.test:10001/virtual-server/remote.cgi")]
    [InlineData("http://panel.example.test:10000/virtual-server/remote.cgi")]
    public async Task SendAsync_AnswerFromAnotherAddress_ThrowsUnexpectedHostWithoutReadingTheBody(string address)
    {
        var body = new ScriptedBodyStream(0, stallAtEnd: true);
        _panel.ForcedStream = body;
        _panel.AnswerFromAddress = new Uri(address);

        var thrown = await Assert.ThrowsAsync<VirtualminPanelException>(
            () => Client().SendAsync(_endpoint, VirtualminCommands.ListPlans(), CancellationToken.None));

        Assert.Equal(VirtualminFailureKind.UnexpectedHost, thrown.Kind);
        Assert.False(body.Stalled.IsCompleted);
    }

    /// <summary>An answer that names no request cannot be tied to the panel, so it is refused.</summary>
    [Fact]
    public async Task SendAsync_AnswerWithNoRequest_ThrowsUnexpectedHost()
    {
        _panel.OmitAnsweredRequest = true;

        var thrown = await Assert.ThrowsAsync<VirtualminPanelException>(
            () => Client().SendAsync(_endpoint, VirtualminCommands.ListPlans(), CancellationToken.None));

        Assert.Equal(VirtualminFailureKind.UnexpectedHost, thrown.Kind);
    }

    /// <summary>The same host written in another case, with the scheme's default port, is the same address.</summary>
    [Fact]
    public async Task SendAsync_AnswerFromTheSameAddressInAnotherCase_IsRead()
    {
        _panel.AnswerFromAddress = new Uri("https://PANEL.example.test:10000/other/path");

        var reply = await Client().SendAsync(_endpoint, VirtualminCommands.ListPlans(), CancellationToken.None);

        Assert.True(reply.Succeeded);
    }

    /// <summary>
    /// The panel's error text is cut for the log without splitting a surrogate pair, so the line never holds half of a
    /// character.
    /// </summary>
    [Fact]
    public async Task SendAsync_LongRefusalEndingInASurrogatePair_IsCutBeforeThePair()
    {
        _panel.AddAccount("example.test", "exampleuser");
        _panel.RefuseWritesWith = new string('a', 299) + "\U0001F600" + "tail";
        var command = VirtualminCommands.ChangePassword("example.test", "pw-echoed-1");

        await Client().SendAsync(_endpoint, command, CancellationToken.None);

        var line = Assert.Single(_logs.Lines);
        Assert.Contains(new string('a', 299), line, StringComparison.Ordinal);
        Assert.DoesNotContain("tail", line, StringComparison.Ordinal);
        Assert.DoesNotContain(line, char.IsSurrogate);
    }

    /// <summary>A password the panel echoes back in an error never reaches the log.</summary>
    [Fact]
    public async Task SendAsync_RefusalThatEchoesThePassword_IsLoggedMasked()
    {
        _panel.AddAccount("example.test", "exampleuser");
        _panel.RefuseWritesWith = "Cannot set the password pw-echoed-1 for the server";
        var command = VirtualminCommands.ChangePassword("example.test", "pw-echoed-1");

        var reply = await Client().SendAsync(_endpoint, command, CancellationToken.None);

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

    /// <summary>Builds the client under test over the fake panel.</summary>
    /// <returns>The client.</returns>
    private VirtualminApiClient Client()
    {
        return new VirtualminApiClient(_transport, _clock, _logs.CreateLogger<VirtualminApiClient>());
    }

    /// <summary>The text a plain-text program prints is carried in the reply, with no entries.</summary>
    [Fact]
    public async Task SendAsync_AnswerWithOutput_ReturnsTheText()
    {
        _panel.ForcedBody = """{"status":"success","output":"a.test\nb.test\n"}""";

        var reply = await Client().SendAsync(_endpoint, VirtualminCommands.ListTopLevelNames(), CancellationToken.None);

        Assert.True(reply.Succeeded);
        Assert.Equal("a.test\nb.test\n", reply.Output);
        Assert.Empty(reply.Entries);
    }

    /// <summary>An answer that prints nothing has no output.</summary>
    [Fact]
    public async Task SendAsync_AnswerWithoutOutput_HasNoText()
    {
        _panel.ForcedBody = """{"status":"success"}""";

        var reply = await Client().SendAsync(_endpoint, VirtualminCommands.ListTopLevelNames(), CancellationToken.None);

        Assert.Null(reply.Output);
    }
}
