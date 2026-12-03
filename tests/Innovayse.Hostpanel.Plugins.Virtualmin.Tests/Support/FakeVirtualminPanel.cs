using System.Net;
using System.Text;
using System.Text.Json;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Support;

/// <summary>
/// The fake panel: the HTTP boundary only. It keeps its accounts in memory, answers the remote API programs the plugin
/// uses in the JSON shape the panel documents, enforces the panel's own rules (a repeat of a disable is an error, a
/// weak password is refused) so the plugin cannot rely on a forgiving panel, and records every request.
/// </summary>
internal sealed class FakeVirtualminPanel : HttpMessageHandler
{
    /// <summary>The panel user the fake accepts.</summary>
    public const string AdminUser = "panel-admin";

    /// <summary>The password of <see cref="AdminUser"/>; a synthetic value.</summary>
    public const string AdminPassword = "panel-secret-9";

    /// <summary>The shortest password the fake accepts.</summary>
    private const int MinPasswordLength = 6;

    /// <summary>The programs that change something, whose answer a test can lose.</summary>
    private static readonly string[] WritePrograms =
    [
        "create-domain",
        "disable-domain",
        "enable-domain",
        "delete-domain",
        "modify-domain",
        "generate-letsencrypt-cert",
    ];

    /// <summary>The accounts by domain name.</summary>
    private readonly Dictionary<string, FakeAccount> _accounts = new();

    /// <summary>Gets the plans the panel offers.</summary>
    public List<string> Plans { get; } = ["Basic", "Pro"];

    /// <summary>
    /// Gets the labelled limits the plan listing prints for a plan, by plan name, in the JSON form of the labels. A plan
    /// without an entry prints its name only.
    /// </summary>
    public Dictionary<string, Dictionary<string, string>> PlanLimits { get; } = new();

    /// <summary>Gets every request received, in order.</summary>
    public List<RecordedRequest> Requests { get; } = new();

    /// <summary>
    /// Gets or sets a value indicating whether every request is answered with HTTP 401, as if the credentials were
    /// wrong.
    /// </summary>
    public bool RejectCredentials { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the panel signs the user in but refuses to run remote commands for
    /// them: HTTP 200 with the status word <c>error</c> and the permission sentence.
    /// </summary>
    public bool DenyRemoteCommands { get; set; }

    /// <summary>Gets or sets a value indicating whether the panel cannot be reached at all.</summary>
    public bool Offline { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the panel never sends its headers, so the client's own timeout cuts
    /// the wait off the way the host's transport does.
    /// </summary>
    public bool HeaderTimeout { get; set; }

    /// <summary>
    /// Gets or sets an HTTP status to answer every authorised request with, or <see langword="null"/> to answer
    /// normally.
    /// </summary>
    public HttpStatusCode? ForcedStatus { get; set; }

    /// <summary>
    /// Gets or sets a body to answer every authorised request with, or <see langword="null"/> to answer normally.
    /// </summary>
    public string? ForcedBody { get; set; }

    /// <summary>
    /// Gets or sets a stream to answer every authorised request with as the body, or <see langword="null"/> to answer
    /// normally. The stream has no known length unless <see cref="ForcedContentLength"/> declares one.
    /// </summary>
    public Stream? ForcedStream { get; set; }

    /// <summary>
    /// Gets or sets the length the answer declares in its <c>Content-Length</c> header when it is sent as
    /// <see cref="ForcedStream"/>, or <see langword="null"/> to declare none.
    /// </summary>
    public long? ForcedContentLength { get; set; }

    /// <summary>
    /// Gets or sets the address every answer claims to come from, as after a redirect to another host, or
    /// <see langword="null"/> to answer from the address the request was sent to.
    /// </summary>
    public Uri? AnswerFromAddress { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the answers carry no request at all, as a response that was built
    /// without one.
    /// </summary>
    public bool OmitAnsweredRequest { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the next change is carried out and its answer then lost, as a dropped
    /// connection would.
    /// </summary>
    public bool LoseNextWriteAnswer { get; set; }

    /// <summary>
    /// Gets or sets an error text to refuse every change with, or <see langword="null"/> to carry changes out.
    /// </summary>
    public string? RefuseWritesWith { get; set; }

    /// <summary>
    /// Gets or sets the Virtualmin version the info program reports, or <see langword="null"/> for a panel that has no
    /// info program.
    /// </summary>
    public string? PanelVersion { get; set; } = "7.9.0.pro-1";

    /// <summary>
    /// Gets or sets the text the login link program prints, or <see langword="null"/> to print a link to the panel
    /// itself.
    /// </summary>
    public string? LoginLinkOutput { get; set; }

    /// <summary>
    /// Gets or sets a value that makes the panel answer the login link program as an older Virtualmin does, with the
    /// sentence the remote program prints for a program it does not have.
    /// </summary>
    public bool LoginLinkProgramMissing { get; set; }

    /// <summary>Gets the domains a certificate was requested for.</summary>
    public List<string> CertificateRequests { get; } = [];

    /// <summary>
    /// Gets or sets a value indicating whether the panel refuses a certificate request, as it does for a domain that
    /// does not resolve to the server yet.
    /// </summary>
    public bool RefuseCertificates { get; set; }

    /// <summary>Gets the accounts the panel holds.</summary>
    public IReadOnlyCollection<FakeAccount> Accounts => _accounts.Values;

    /// <summary>Adds an account directly, as if it had been made in the panel itself.</summary>
    /// <param name="domain">The domain name.</param>
    /// <param name="username">The owner's user name.</param>
    /// <param name="plan">The plan name.</param>
    /// <returns>The account, so a test can adjust it.</returns>
    public FakeAccount AddAccount(string domain, string username, string plan = "Basic")
    {
        var account = new FakeAccount { Domain = domain, Username = username, Plan = plan };
        _accounts[domain] = account;
        return account;
    }

    /// <summary>Finds an account.</summary>
    /// <param name="domain">The domain name.</param>
    /// <returns>The account, or <see langword="null"/> when the panel holds none.</returns>
    public FakeAccount? Find(string domain)
    {
        return _accounts.GetValueOrDefault(domain);
    }

    /// <summary>Counts the requests that asked for a program.</summary>
    /// <param name="program">The wire name of the program.</param>
    /// <returns>How many requests asked for it.</returns>
    public int CallsTo(string program)
    {
        return Requests.Count(request => request.Program == program);
    }

    /// <summary>
    /// Answers a request the way the panel would, records it, and names the request the answer belongs to, as the real
    /// transport does after any redirect.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The canned response.</returns>
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var response = await AnswerAsync(request, cancellationToken);
        if (AnswerFromAddress is { } other)
        {
            response.RequestMessage = new HttpRequestMessage(request.Method, other);
        }
        else if (!OmitAnsweredRequest)
        {
            response.RequestMessage = request;
        }

        return response;
    }

    /// <summary>Answers a request the way the panel would and records it.</summary>
    /// <param name="request">The request.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The canned response.</returns>
    private async Task<HttpResponseMessage> AnswerAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var recorded = await RecordAsync(request, cancellationToken);
        Requests.Add(recorded);

        if (Offline)
        {
            throw new HttpRequestException("The fake panel is offline.");
        }

        if (HeaderTimeout)
        {
            throw new TaskCanceledException("The fake panel did not answer in time.");
        }

        var expected = "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes(AdminUser + ":" + AdminPassword));
        if (RejectCredentials || recorded.Authorization != expected)
        {
            return Reply(HttpStatusCode.Unauthorized, string.Empty);
        }

        if (ForcedStatus is { } forced)
        {
            return Reply(forced, ForcedBody ?? string.Empty);
        }

        if (DenyRemoteCommands)
        {
            return Reply(HttpStatusCode.OK, RemoteCommandsDenied());
        }

        if (ForcedStream is not null)
        {
            return ReplyWithStream(ForcedStream, ForcedContentLength);
        }

        if (ForcedBody is not null)
        {
            return Reply(HttpStatusCode.OK, ForcedBody);
        }

        var program = recorded.Program;
        var isWrite = WritePrograms.Contains(program);
        var json = isWrite && RefuseWritesWith is not null ? Failure(RefuseWritesWith) : Handle(program, recorded);
        if (isWrite && LoseNextWriteAnswer)
        {
            LoseNextWriteAnswer = false;
            throw new HttpRequestException("The answer was lost.");
        }

        return Reply(HttpStatusCode.OK, json);
    }

    /// <summary>Captures a request, decoding its form body.</summary>
    /// <param name="request">The request.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The captured request.</returns>
    private static async Task<RecordedRequest> RecordAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(ct);
        var form = new Dictionary<string, string>();
        var fields = new List<KeyValuePair<string, string>>();
        foreach (var pair in body.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = pair.Split('=', 2);
            var name = Uri.UnescapeDataString(parts[0].Replace('+', ' '));
            var value = parts.Length > 1 ? Uri.UnescapeDataString(parts[1].Replace('+', ' ')) : string.Empty;
            form[name] = value;
            fields.Add(new KeyValuePair<string, string>(name, value));
        }

        var uri = request.RequestUri!;
        return new RecordedRequest(
            request.Method,
            uri.Scheme,
            uri.Host,
            uri.Port,
            uri.AbsolutePath,
            uri.Query,
            request.Headers.Authorization?.ToString(),
            form,
            fields);
    }

    /// <summary>Builds an HTTP response with a JSON body.</summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="body">The body text.</param>
    /// <returns>The response.</returns>
    private static HttpResponseMessage Reply(HttpStatusCode status, string body)
    {
        return new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
    }

    /// <summary>Builds an HTTP 200 response whose body is read from a stream the test controls.</summary>
    /// <param name="body">The stream the body is read from.</param>
    /// <param name="declaredLength">
    /// The length to declare in the <c>Content-Length</c> header, or <see langword="null"/> to declare none.
    /// </param>
    /// <returns>The response.</returns>
    private static HttpResponseMessage ReplyWithStream(Stream body, long? declaredLength)
    {
        var content = new StreamContent(body);
        content.Headers.ContentLength = declaredLength;
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
    }

    /// <summary>Builds the JSON the remote program prints for a user who may not run remote commands.</summary>
    /// <returns>The JSON text.</returns>
    private static string RemoteCommandsDenied()
    {
        return JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["status"] = "error",
            ["error"] = "You are not allowed to run remote commands",
        });
    }

    /// <summary>Builds the JSON of a call the panel carried out.</summary>
    /// <param name="data">
    /// The list entries to include, an empty list included as the panel answers it, or <see langword="null"/> for a
    /// call that lists nothing.
    /// </param>
    /// <param name="output">
    /// The text the program printed besides its data, or <see langword="null"/> for a call that prints none.
    /// </param>
    /// <returns>The JSON text.</returns>
    private static string Success(IReadOnlyList<object>? data = null, string? output = null)
    {
        var body = new Dictionary<string, object?> { ["status"] = "success" };
        if (data is not null)
        {
            body["data"] = data;
        }

        if (output is not null)
        {
            body["output"] = output;
        }

        return JsonSerializer.Serialize(body);
    }

    /// <summary>Builds the JSON of a call the panel refused.</summary>
    /// <param name="error">The panel's error text.</param>
    /// <returns>The JSON text.</returns>
    private static string Failure(string error)
    {
        return JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["status"] = "failure",
            ["error"] = error,
            ["exit_status"] = 1,
        });
    }

    /// <summary>Builds one entry of a multi-line listing.</summary>
    /// <param name="name">The entry's name.</param>
    /// <param name="values">The labelled values.</param>
    /// <returns>The entry as a JSON-ready object.</returns>
    private static object Entry(string name, Dictionary<string, string[]> values)
    {
        return new Dictionary<string, object?> { ["name"] = name, ["values"] = values };
    }

    /// <summary>
    /// Describes an account with the labels of a multi-line listing in the JSON form: the printed label in lower case
    /// with underscores.
    /// </summary>
    /// <param name="account">The account.</param>
    /// <returns>The labelled values.</returns>
    private static Dictionary<string, string[]> Describe(FakeAccount account)
    {
        var values = new Dictionary<string, string[]>
        {
            ["id"] = ["1"],
            ["plan"] = [account.Plan],
            ["username"] = [account.Username],
            ["server_block_quota"] = [account.QuotaBlocks == 0 ? "Unlimited" : account.QuotaBlocks.ToString()],
            ["server_byte_quota_used"] = [account.QuotaUsedBytes.ToString()],
            ["bandwidth_byte_limit"] = [account.BandwidthLimit == 0 ? "Unlimited" : account.BandwidthLimit.ToString()],
            ["bandwidth_byte_usage"] = [account.BandwidthUsage.ToString()],
            ["maximum_mailboxes"] = [LimitText(account.MailboxesLimit)],
            ["maximum_databases"] = [LimitText(account.DatabasesLimit)],
            ["maximum_sub-servers"] = [LimitText(account.DomainsLimit)],
        };
        if (account.Disabled)
        {
            values["disabled"] = ["Manually"];
        }

        return values;
    }

    /// <summary>Writes a count limit the way the panel prints it.</summary>
    /// <param name="limit">The limit; zero is unlimited.</param>
    /// <returns>The number, or the word the panel prints for no limit.</returns>
    private static string LimitText(int limit)
    {
        return limit == 0 ? "Unlimited" : limit.ToString();
    }

    /// <summary>Runs one program against the accounts.</summary>
    /// <param name="program">The wire name of the program.</param>
    /// <param name="request">The request, with its form fields.</param>
    /// <returns>The JSON answer.</returns>
    private string Handle(string program, RecordedRequest request)
    {
        var form = request.Form;
        return program switch
        {
            "list-domains" => ListDomains(request),
            "list-plans" => ListPlans(),
            "create-domain" => CreateDomain(form),
            "disable-domain" => SetDisabled(form, disabled: true),
            "enable-domain" => SetDisabled(form, disabled: false),
            "delete-domain" => DeleteDomain(form),
            "modify-domain" => ModifyDomain(form),
            "generate-letsencrypt-cert" => GenerateCertificate(form),
            "create-login-link" => CreateLoginLink(request),
            "info" when PanelVersion is not null => Success(output: "host name: panel.example.test\nvirtualmin version: "
                + PanelVersion + "\nwebmin version: 2.105\n"),
            _ => Failure("Unknown program " + program),
        };
    }

    /// <summary>Answers a request for a login link: the panel's own address, or the text a test set.</summary>
    /// <param name="request">The request.</param>
    /// <returns>The JSON answer.</returns>
    private string CreateLoginLink(RecordedRequest request)
    {
        if (LoginLinkProgramMissing)
        {
            return JsonSerializer.Serialize(new Dictionary<string, object?>
            {
                ["status"] = "error",
                ["error"] = "Remote program create-login-link does not exist",
            });
        }

        var domain = request.Form["domain"];
        if (!_accounts.ContainsKey(domain))
        {
            return Failure("Virtual server " + domain + " does not exist");
        }

        return Success(output: LoginLinkOutput
            ?? $"{request.Scheme}://{request.Host}:{request.Port}/session_login.cgi?login={domain}&once=1\n");
    }

    /// <summary>
    /// Answers a plan listing the way the panel does: each entry is named by the plan's id and the plan's name is a
    /// labelled value.
    /// </summary>
    /// <returns>The JSON answer.</returns>
    private string ListPlans()
    {
        var entries = new List<object>();
        for (var index = 0; index < Plans.Count; index++)
        {
            var values = new Dictionary<string, string[]> { ["name"] = [Plans[index]] };
            if (PlanLimits.TryGetValue(Plans[index], out var limits))
            {
                foreach (var (label, value) in limits)
                {
                    values[label] = [value];
                }
            }

            entries.Add(Entry((index + 1).ToString(), values));
        }

        return Success(entries);
    }

    /// <summary>
    /// Answers the listing as the panel's <c>list-domains</c> does: a domain or user filter that matches nothing is a
    /// failure with the panel's own sentence (<c>get_domains_by_names_users</c>), while an unfiltered listing of
    /// nothing is an empty list.
    /// </summary>
    /// <param name="request">The request, with its form fields; the domain field may repeat.</param>
    /// <returns>The JSON answer: the entries, or the names alone when the request asks for names only.</returns>
    private string ListDomains(RecordedRequest request)
    {
        var form = request.Form;
        IEnumerable<FakeAccount> matches = _accounts.Values;
        var domains = request.Fields.Where(field => field.Key == "domain").Select(field => field.Value).ToList();
        var missing = domains.FirstOrDefault(domain => !_accounts.ContainsKey(domain));
        if (missing is not null)
        {
            return Failure("Virtual server " + missing + " does not exist");
        }

        if (domains.Count > 0)
        {
            matches = matches.Where(account => domains.Contains(account.Domain));
        }

        if (form.TryGetValue("user", out var user))
        {
            matches = matches.Where(account => account.Username == user);
            if (!matches.Any())
            {
                return Failure("No top-level domain owned by " + user + " exists");
            }
        }

        if (form.ContainsKey("name-only"))
        {
            return Success(output: string.Concat(matches.Select(account => account.Domain + "\n")));
        }

        return Success(matches.Select(account => Entry(account.Domain, Describe(account))).ToList());
    }

    /// <summary>Creates an account, refusing what the panel refuses.</summary>
    /// <param name="form">The form fields of the request.</param>
    /// <returns>The JSON answer.</returns>
    private string CreateDomain(IReadOnlyDictionary<string, string> form)
    {
        var domain = form["domain"];
        var user = form["user"];
        if (_accounts.ContainsKey(domain))
        {
            return Failure("A virtual server named " + domain + " already exists");
        }

        if (_accounts.Values.Any(account => account.Username == user))
        {
            return Failure("The username " + user + " is already in use");
        }

        if (!Plans.Contains(form["plan"]))
        {
            return Failure("Plan " + form["plan"] + " does not exist");
        }

        if (form["pass"].Length < MinPasswordLength)
        {
            return Failure("The password is too short");
        }

        _accounts[domain] = new FakeAccount
        {
            Domain = domain,
            Username = user,
            Plan = form["plan"],
            Password = form["pass"],
        };
        return Success();
    }

    /// <summary>Disables or enables an account; the panel refuses a repeat.</summary>
    /// <param name="form">The form fields of the request.</param>
    /// <param name="disabled">The state to set.</param>
    /// <returns>The JSON answer.</returns>
    private string SetDisabled(IReadOnlyDictionary<string, string> form, bool disabled)
    {
        if (!_accounts.TryGetValue(form["domain"], out var account))
        {
            return Failure("Virtual server " + form["domain"] + " does not exist");
        }

        if (account.Disabled == disabled)
        {
            return Failure(disabled ? "Virtual server is already disabled" : "Virtual server is not disabled");
        }

        account.Disabled = disabled;
        return Success();
    }

    /// <summary>Deletes an account.</summary>
    /// <param name="form">The form fields of the request.</param>
    /// <returns>The JSON answer.</returns>
    private string DeleteDomain(IReadOnlyDictionary<string, string> form)
    {
        return _accounts.Remove(form["domain"])
            ? Success()
            : Failure("Virtual server " + form["domain"] + " does not exist");
    }

    /// <summary>Changes the plan or the password of an account.</summary>
    /// <param name="form">The form fields of the request.</param>
    /// <returns>The JSON answer.</returns>
    private string ModifyDomain(IReadOnlyDictionary<string, string> form)
    {
        if (!_accounts.TryGetValue(form["domain"], out var account))
        {
            return Failure("Virtual server " + form["domain"] + " does not exist");
        }

        if (form.TryGetValue("apply-plan", out var plan))
        {
            if (!Plans.Contains(plan))
            {
                return Failure("Plan " + plan + " does not exist");
            }

            account.Plan = plan;
        }

        if (form.TryGetValue("quota", out var quota))
        {
            account.QuotaBlocks = long.Parse(quota);
        }

        if (form.TryGetValue("bw", out var bandwidth))
        {
            account.BandwidthLimit = long.Parse(bandwidth);
        }

        if (form.TryGetValue("pass", out var password))
        {
            if (password.Length < MinPasswordLength)
            {
                return Failure("The password is too short");
            }

            account.Password = password;
        }

        return Success();
    }

    /// <summary>Answers a certificate request: recorded, or refused as the panel refuses an unreachable domain.</summary>
    /// <param name="form">The form fields of the request.</param>
    /// <returns>The JSON answer.</returns>
    private string GenerateCertificate(IReadOnlyDictionary<string, string> form)
    {
        if (RefuseCertificates)
        {
            return Failure("The domain " + form["domain"] + " could not be reached from the Internet");
        }

        CertificateRequests.Add(form["domain"]);
        return Success();
    }
}
