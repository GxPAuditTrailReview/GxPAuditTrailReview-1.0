using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace AuditTrailReview.UIPlaywrightTest.TestCase;

/// <summary>TC-UI-003: invalid credentials are rejected with a clear validation error.</summary>
[TestClass]
public class InvalidLoginShowsErrorTest : UiTestBase
{
    [TestMethod]
    public async Task InvalidCredentialsAreRejectedWithError()
    {
        await Page.GotoAsync("/Identity/Account/Login");
        await Page.FillAsync("#Input_Email", "invalid@example.com");
        await Page.FillAsync("#Input_Password", "WrongPassword123!");
        await Page.ClickAsync("#login-submit");

        await Assertions.Expect(Page).ToHaveURLAsync(new Regex("/Identity/Account/Login", RegexOptions.IgnoreCase));

        var validationSummary = Page.Locator("div[role='alert'].text-danger");
        await Assertions.Expect(validationSummary).ToBeVisibleAsync();
        await Assertions.Expect(validationSummary).ToContainTextAsync("Invalid login attempt");
    }
}
