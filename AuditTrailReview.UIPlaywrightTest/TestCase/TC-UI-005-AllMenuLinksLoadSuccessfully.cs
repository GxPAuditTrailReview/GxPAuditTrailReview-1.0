using Microsoft.Playwright;

namespace AuditTrailReview.UIPlaywrightTest.TestCase;

/// <summary>
/// TC-UI-005: logs in, then clicks every link in the top navbar -- including each dropdown's
/// items -- asserting every one of them loads without an HTTP error. Covers the same surface as
/// AuditTrailReview.UISeleniumTest's TC-603-MenuNavigation, but discovers the links from the
/// rendered DOM instead of hardcoding each one, so a menu item added later is picked up
/// automatically. URL and login credentials come from TestConfig (appsettings.json /
/// appsettings.Development.json / ATR_PLAYWRIGHT_* environment variables), so this can run
/// against any environment -- including a CI pipeline -- without code changes.
/// </summary>
[TestClass]
public class AllMenuLinksLoadSuccessfullyTest : UiTestBase
{
    // The brand logo link (outside <ul class="navbar-nav">) is intentionally not included --
    // it always points at Dashboard, which the "Dashboard" nav item below already covers.
    private const string NavItemSelector = "header nav ul.navbar-nav > li.nav-item";

    [TestMethod]
    public async Task AllMenuLinksLoadSuccessfully()
    {
        RequireCredentials();

        await LogInAsync();

        var failures = new List<string>();
        var visitedCount = 0;

        var navItemCount = await Page.Locator(NavItemSelector).CountAsync();
        for (var i = 0; i < navItemCount; i++)
        {
            // Re-resolved against the current page on every call below, so this stays valid
            // even though we navigate away and back to Dashboard between links.
            var navItem = Page.Locator(NavItemSelector).Nth(i);
            var dropdownToggle = navItem.Locator("a.dropdown-toggle");

            if (await dropdownToggle.CountAsync() > 0)
            {
                var dropdownLinkCount = await navItem.Locator("div.dropdown-menu a.dropdown-item[href]").CountAsync();
                for (var j = 0; j < dropdownLinkCount; j++)
                {
                    await dropdownToggle.ClickAsync();
                    var dropdownLink = navItem.Locator("div.dropdown-menu a.dropdown-item[href]").Nth(j);
                    await VisitAsync(dropdownLink, failures);
                    visitedCount++;
                    await ResetToDashboardAsync();
                }
            }
            else
            {
                var navLink = navItem.Locator("a.nav-link[href]").First;
                if (await navLink.CountAsync() == 0)
                    continue; // e.g. the notification bell: a dropdown with no static <a href> items

                await VisitAsync(navLink, failures);
                visitedCount++;
                await ResetToDashboardAsync();
            }
        }

        Assert.IsGreaterThan(0, visitedCount,
            "No navigation links were found -- check login succeeded and _Layout.cshtml's nav markup still matches NavItemSelector.");
        Assert.IsEmpty(failures,
            "Links that failed to load:" + Environment.NewLine + string.Join(Environment.NewLine, failures));
    }

    private async Task ResetToDashboardAsync() => await Page.GotoAsync("/Dashboard/Index");

    private async Task VisitAsync(ILocator link, List<string> failures)
    {
        var href = await link.GetAttributeAsync("href");
        if (string.IsNullOrWhiteSpace(href) || href.StartsWith('#') || href.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase))
            return;

        IResponse? response;
        try
        {
            var responseTask = Page.WaitForResponseAsync(r => r.Request.IsNavigationRequest);
            await link.ClickAsync();
            response = await responseTask;
        }
        catch (Exception ex)
        {
            failures.Add($"{href} -> {ex.Message}");
            return;
        }

        if (!response.Ok)
            failures.Add($"{href} -> HTTP {response.Status}");
    }
}
