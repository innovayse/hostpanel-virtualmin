using System.Net;
using System.Text;
using System.Text.Json;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Support;

/// <summary>
/// The fake panel: the HTTP boundary only. It keeps its accounts in memory, answers the remote API programs the plugin uses
/// in the JSON shape the panel documents, enforces the panel's own rules (a repeat of a disable is an error, a weak password
/// is refused) so the plugin cannot rely on a forgiving panel, and records every request.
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
    private static readonly string[] WritePrograms = ["create-domain", "disable-domain", "enable-domain", "delete-domain", "modify-domain"];

    /// <summary>The accounts by domain name.</summary>
    private readonly Dictionary<string, FakeAccount> _accounts = new();

    /// <summary>Gets the plans the panel offers.</summary>
    public List<string> Plans { get; } = ["Basic", "Pro"];

    /// <summary>Gets every request received, in order.</summary>
    public List<RecordedRequest> Requests { get; } = new();

    /// <summary>Gets or sets a value indicating whether every request is answered with HTTP 401, as if the credentials were wrong.</summary>
    public bool RejectCredentials { get; set; }

    /// <summary>Gets or sets a value indicating whether the panel cannot be reached at all.</summary>
    public bool Offline { get; set; }

    /// <summary>Gets or sets an HTTP status to answer every authorised request with, or <see langword="null"/> to answer normally.</summary>
    public HttpStatusCode? ForcedStatus { get; set; }

    /// <summary>Gets or sets a body to answer every authorised request with, or <see langword="null"/> to answer normally.</summary>
    public string? ForcedBody { get; set; }

    /// <summary>Gets or sets a value indicating whether the next change is carried out and its answer then lost, as a dropped connection would.</summary>
    public bool LoseNextWriteAnswer { get; set; }

    /// <summary>Gets or sets an error text to refuse every change with, or <see langword="null"/> to carry changes out.</summary>
    public string? RefuseWritesWith { get; set; }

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

    /// <summary>Answers a request the way the panel would and records it.</summary>
    /// <param name="request">The request.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The canned response.</returns>
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var recorded = await RecordAsync(request, cancellationToken);
        Requests.Add(recorded);

        if (Offline)
        {
            throw new HttpRequestException("The fake panel is offline.");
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

        if (ForcedBody is not null)
        {
            return Reply(HttpStatusCode.OK, ForcedBody);
        }

        var program = recorded.Program;
        var isWrite = WritePrograms.Contains(program);
        var json = isWrite && RefuseWritesWith is not null ? Failure(RefuseWritesWith) : Handle(program, recorded.Form);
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
        foreach (var pair in body.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = pair.Split('=', 2);
            var name = Uri.UnescapeDataString(parts[0].Replace('+', ' '));
            var value = parts.Length > 1 ? Uri.UnescapeDataString(parts[1].Replace('+', ' ')) : string.Empty;
            form[name] = value;
        }

        var uri = request.RequestUri!;
        return new RecordedRequest(request.Method, uri.Scheme, uri.Host, uri.Port, uri.AbsolutePath, uri.Query, request.Headers.Authorization?.ToString(), form);
    }

    /// <summary>Builds an HTTP response with a JSON body.</summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="body">The body text.</param>
    /// <returns>The response.</returns>
    private static HttpResponseMessage Reply(HttpStatusCode status, string body)
    {
        return new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
    }

    /// <summary>Builds the JSON of a call the panel carried out.</summary>
    /// <param name="data">The list entries to include, or <see langword="null"/> to leave the member out as the panel does.</param>
    /// <returns>The JSON text.</returns>
    private static string Success(IReadOnlyList<object>? data = null)
    {
        var body = new Dictionary<string, object?> { ["status"] = "success" };
        if (data is { Count: > 0 })
        {
            body["data"] = data;
        }

        return JsonSerializer.Serialize(body);
    }

    /// <summary>Builds the JSON of a call the panel refused.</summary>
    /// <param name="error">The panel's error text.</param>
    /// <returns>The JSON text.</returns>
    private static string Failure(string error)
    {
        return JsonSerializer.Serialize(new Dictionary<string, object?> { ["status"] = "failure", ["error"] = error, ["exit_status"] = 1 });
    }

    /// <summary>Builds one entry of a multi-line listing.</summary>
    /// <param name="name">The entry's name.</param>
    /// <param name="values">The labelled values.</param>
    /// <returns>The entry as a JSON-ready object.</returns>
    private static object Entry(string name, Dictionary<string, string[]> values)
    {
        return new Dictionary<string, object?> { ["name"] = name, ["values"] = values };
    }

    /// <summary>Runs one program against the accounts.</summary>
    /// <param name="program">The wire name of the program.</param>
    /// <param name="form">The form fields of the request.</param>
    /// <returns>The JSON answer.</returns>
    private string Handle(string program, IReadOnlyDictionary<string, string> form)
    {
        return program switch
        {
            "list-domains" => ListDomains(form),
            "list-plans" => Success(Plans.Select(plan => Entry(plan, new Dictionary<string, string[]> { ["Plan ID"] = ["1"] })).ToList()),
            "create-domain" => CreateDomain(form),
            "disable-domain" => SetDisabled(form, disabled: true),
            "enable-domain" => SetDisabled(form, disabled: false),
            "delete-domain" => DeleteDomain(form),
            "modify-domain" => ModifyDomain(form),
            _ => Failure("Unknown program " + program),
        };
    }

    /// <summary>Answers the listing, filtered by the domain and user fields.</summary>
    /// <param name="form">The form fields of the request.</param>
    /// <returns>The JSON answer.</returns>
    private string ListDomains(IReadOnlyDictionary<string, string> form)
    {
        var matches = _accounts.Values
            .Where(account => !form.TryGetValue("domain", out var domain) || account.Domain == domain)
            .Where(account => !form.TryGetValue("user", out var user) || account.Username == user)
            .Select(account => Entry(account.Domain, Describe(account)))
            .ToList();
        return Success(matches);
    }

    /// <summary>Describes an account with the labels of a multi-line listing.</summary>
    /// <param name="account">The account.</param>
    /// <returns>The labelled values.</returns>
    private static Dictionary<string, string[]> Describe(FakeAccount account)
    {
        var values = new Dictionary<string, string[]>
        {
            ["ID"] = ["1"],
            ["Plan name"] = [account.Plan],
            ["Server block quota"] = [account.QuotaBlocks.ToString()],
            ["Server quota used"] = [account.QuotaUsedBlocks.ToString()],
            ["Bandwidth limit"] = [account.BandwidthLimit.ToString()],
            ["Bandwidth usage"] = [account.BandwidthUsage.ToString()],
        };
        if (account.Disabled)
        {
            values["Disabled"] = ["Yes"];
        }

        return values;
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

        _accounts[domain] = new FakeAccount { Domain = domain, Username = user, Plan = form["plan"], Password = form["pass"] };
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
}
