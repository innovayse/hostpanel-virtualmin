using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Application;

/// <summary>Listing the accounts the panel holds, for the host's reconciliation.</summary>
public sealed class ListAccountsTests
{
    /// <summary>The real plugin over the fake panel.</summary>
    private readonly PluginHarness _harness = new();

    /// <summary>
    /// Every account is listed once with its domain as the reference, its status, its plan and the panel's login
    /// address.
    /// </summary>
    [Fact]
    public async Task ListAccounts_SeveralAccounts_ListsEachWithItsDetails()
    {
        _harness.Panel.AddAccount("a.test", "usera", "Basic");
        _harness.Panel.AddAccount("b.test", "userb", "Pro").Disabled = true;

        var accounts = await ProvisioningContract.AssertListAccountsIsCompleteAsync(
            _harness.Plugin,
            _harness.Server,
            5,
            CancellationToken.None);

        Assert.Equal(2, accounts.Count);
        var first = accounts.Single(account => account.ProvisioningRef == "a.test");
        Assert.Equal("a.test", first.Domain);
        Assert.Equal(PanelAccountStatus.Active, first.Status);
        Assert.Equal("Basic", first.PackageName);
        Assert.Equal("https://panel.example.test:10000/", first.ControlPanelUrl);
        var second = accounts.Single(account => account.ProvisioningRef == "b.test");
        Assert.Equal(PanelAccountStatus.Suspended, second.Status);
    }

    /// <summary>A panel with fewer accounts than a page has one page and no next cursor.</summary>
    [Fact]
    public async Task ListAccounts_FirstPage_HasNoNextCursor()
    {
        _harness.Panel.AddAccount("a.test", "usera");
        var context = new PanelListAccountsContext(_harness.Server, null);

        var page = await _harness.Plugin.ListAccountsAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, page.Outcome);
        Assert.Null(page.NextCursor);
        Assert.Single(page.Accounts);
    }

    /// <summary>A panel with no accounts lists an empty page.</summary>
    [Fact]
    public async Task ListAccounts_EmptyPanel_ListsNothing()
    {
        var context = new PanelListAccountsContext(_harness.Server, null);

        var page = await _harness.Plugin.ListAccountsAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, page.Outcome);
        Assert.Empty(page.Accounts);
    }

    /// <summary>A reseller listing is refused with the other reason and the panel is not asked.</summary>
    [Fact]
    public async Task ListAccounts_ResellerLevel_IsRefusedWithoutAnyPanelCall()
    {
        _harness.Panel.AddAccount("a.test", "usera");
        var context = new PanelListAccountsContext(_harness.Server, null) { Level = PanelAccountLevel.Reseller };

        var page = await _harness.Plugin.ListAccountsAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, page.Outcome);
        Assert.Equal(PanelRefusalReason.Other, page.Reason);
        Assert.Empty(_harness.Panel.Requests);
    }

    /// <summary>The user level lists the accounts as a listing with no level does.</summary>
    [Fact]
    public async Task ListAccounts_UserLevel_ListsTheAccounts()
    {
        _harness.Panel.AddAccount("a.test", "usera");
        var context = new PanelListAccountsContext(_harness.Server, null) { Level = PanelAccountLevel.User };

        var page = await _harness.Plugin.ListAccountsAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, page.Outcome);
        Assert.Single(page.Accounts);
    }

    /// <summary>A cursor that is not a domain name is not one the plugin returned, so it is refused.</summary>
    /// <param name="cursor">The cursor.</param>
    [Theory]
    [InlineData("2")]
    [InlineData("not a domain")]
    public async Task ListAccounts_CursorIsNotADomainName_IsRefused(string cursor)
    {
        _harness.Panel.AddAccount("a.test", "usera");
        var context = new PanelListAccountsContext(_harness.Server, cursor);

        var page = await _harness.Plugin.ListAccountsAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, page.Outcome);
        Assert.Empty(_harness.Panel.Requests);
    }

    /// <summary>
    /// A server with more accounts than a page is listed in pages: every account once, in order, and no answer holds
    /// the details of more than a page.
    /// </summary>
    [Fact]
    public async Task ListAccounts_MoreThanAPage_ListsEveryAccountOnceInPages()
    {
        const int total = 250;
        for (var number = 1; number <= total; number++)
        {
            _harness.Panel.AddAccount($"d{number:000}.test", $"user{number:000}");
        }

        var accounts = await ProvisioningContract.AssertListAccountsIsCompleteAsync(
            _harness.Plugin,
            _harness.Server,
            5,
            CancellationToken.None);

        Assert.Equal(total, accounts.Count);
        var references = accounts.Select(account => account.ProvisioningRef).ToList();
        Assert.Equal(references.Order(StringComparer.Ordinal), references);
        var detailCalls = _harness.Panel.Requests
            .Where(request => request.Program == "list-domains" && request.Form.ContainsKey("multiline"))
            .ToList();
        Assert.Equal(3, detailCalls.Count);
        Assert.All(detailCalls, call => Assert.InRange(call.Fields.Count(f => f.Key == "domain"), 1, 100));
    }

    /// <summary>The next cursor of a full page is its last domain name, and the page after it starts above that name.</summary>
    [Fact]
    public async Task ListAccounts_FullPage_NamesItsLastDomainAsTheCursor()
    {
        for (var number = 1; number <= 101; number++)
        {
            _harness.Panel.AddAccount($"d{number:000}.test", $"user{number:000}");
        }

        var first = await _harness.Plugin.ListAccountsAsync(
            new PanelListAccountsContext(_harness.Server, null),
            CancellationToken.None);
        var second = await _harness.Plugin.ListAccountsAsync(
            new PanelListAccountsContext(_harness.Server, first.NextCursor),
            CancellationToken.None);

        Assert.Equal(100, first.Accounts.Count);
        Assert.Equal("d100.test", first.NextCursor);
        Assert.Equal("d101.test", Assert.Single(second.Accounts).ProvisioningRef);
        Assert.Null(second.NextCursor);
    }

    /// <summary>The names are listed with a names-only call, never with the details of every server.</summary>
    [Fact]
    public async Task ListAccounts_AnyPage_NeverAsksForTheDetailsOfEveryServer()
    {
        _harness.Panel.AddAccount("a.test", "usera");

        await _harness.Plugin.ListAccountsAsync(new PanelListAccountsContext(_harness.Server, null), CancellationToken.None);

        Assert.DoesNotContain(
            _harness.Panel.Requests,
            request => request.Form.ContainsKey("multiline") && !request.Form.ContainsKey("domain"));
    }
}
