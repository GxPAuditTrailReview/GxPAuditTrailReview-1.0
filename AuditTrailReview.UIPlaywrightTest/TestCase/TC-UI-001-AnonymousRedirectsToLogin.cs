using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace AuditTrailReview.UIPlaywrightTest.TestCase;

/// <summary>TC-UI-001: an anonymous visitor hitting "/" is redirected to Login.</summary>
[TestClass]
public class AnonymousRedirectsToLoginTest : UiTestBase
{
    [TestMethod]
    public async Task AnonymousVisitorIsRedirectedToLogin()
    {
        await Page.GotoAsync("/");

        await Assertions.Expect(Page).ToHaveURLAsync(new Regex("/Identity/Account/Login", RegexOptions.IgnoreCase));
        await Assertions.Expect(Page.Locator("#Input_Email")).ToBeVisibleAsync();
        await Assertions.Expect(Page.Locator("#Input_Password")).ToBeVisibleAsync();
        await Assertions.Expect(Page.Locator("#login-submit")).ToBeVisibleAsync();
    }
}
