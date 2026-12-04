using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace AuditTrailReview.UIPlaywrightTest.TestCase;

/// <summary>TC-UI-004: logout clears the auth cookie, not just the nav control.</summary>
[TestClass]
public class LogoutBlocksProtectedPagesTest : UiTestBase
{
    [TestMethod]
    public async Task LogoutEndsSessionAndReGuardsProtectedPages()
    {
        RequireCredentials();
        await LogInAsync();

        await Page.ClickAsync("#logout");
        await Page.WaitForURLAsync(url => !url.Contains("/Dashboard", StringComparison.OrdinalIgnoreCase));

        await Page.GotoAsync("/Dashboard/Index");
        await Assertions.Expect(Page).ToHaveURLAsync(new Regex("/Identity/Account/Login", RegexOptions.IgnoreCase));
    }
}
