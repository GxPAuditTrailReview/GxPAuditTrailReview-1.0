using Microsoft.Playwright;

namespace AuditTrailReview.UIPlaywrightTest.TestCase;

/// <summary>TC-UI-008: the static, docs-corpus-backed Help pages render.</summary>
[TestClass]
public class HelpPagesRenderTest : UiTestBase
{
    [TestMethod]
    public async Task HelpAndUserManualPagesRender()
    {
        RequireCredentials();
        await LogInAsync();

        await Page.GotoAsync("/Help/Index");
        await Assertions.Expect(Page.Locator("ol.breadcrumb li.breadcrumb-item.active")).ToHaveTextAsync("Help");
        await Assertions.Expect(Page.GetByText("Getting started with GxPAuditTrailReview")).ToBeVisibleAsync();

        await Page.GotoAsync("/Help/UserManual");
        await Assertions.Expect(Page.Locator("ol.breadcrumb li.breadcrumb-item.active")).ToHaveTextAsync("User manual");
        await Assertions.Expect(Page.Locator(".alert-warning")).Not.ToBeVisibleAsync();
    }
}
