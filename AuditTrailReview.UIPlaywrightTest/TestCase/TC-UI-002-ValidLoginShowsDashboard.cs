using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace AuditTrailReview.UIPlaywrightTest.TestCase;

/// <summary>TC-UI-002: a valid login reaches the Dashboard and its summary cards render.</summary>
[TestClass]
public class ValidLoginShowsDashboardTest : UiTestBase
{
    [TestMethod]
    public async Task ValidLoginReachesDashboardWithSummaryCards()
    {
        RequireCredentials();
        await LogInAsync();

        await Assertions.Expect(Page).ToHaveURLAsync(new Regex("/Dashboard", RegexOptions.IgnoreCase));
        await Assertions.Expect(Page.Locator("ol.breadcrumb li.breadcrumb-item.active")).ToHaveTextAsync("Dashboard");

        foreach (var cardColor in new[] { "primary", "success", "info", "warning" })
        {
            await Assertions.Expect(Page.Locator($".card.bg-{cardColor} .stat-value")).ToBeVisibleAsync();
        }
    }
}
