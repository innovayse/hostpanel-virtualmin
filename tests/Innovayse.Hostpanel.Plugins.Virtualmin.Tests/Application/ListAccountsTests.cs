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

    /// <summary>The panel answers everything at once, so the only page has no next cursor.</summary>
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

    /// <summary>A stale cursor gets an empty last page, never the accounts a second time.</summary>
    [Fact]
    public async Task ListAccounts_WithACursor_ReturnsAnEmptyLastPage()
    {
        _harness.Panel.AddAccount("a.test", "usera");

        var context = new PanelListAccountsContext(_harness.Server, "2");

        var page = await _harness.Plugin.ListAccountsAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, page.Outcome);
        Assert.Empty(page.Accounts);
        Assert.Null(page.NextCursor);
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
}
