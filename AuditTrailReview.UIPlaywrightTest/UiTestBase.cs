using Microsoft.Playwright;

namespace AuditTrailReview.UIPlaywrightTest;

/// <summary>
/// Shared browser setup for the TC-UI-xxx test classes under TestCase/ (one class per test case,
/// like AuditTrailReview.UISeleniumTest/TestCase). Drives Playwright manually rather than via
/// Microsoft.Playwright.MSTest's PageTest/BrowserTest base classes: those classes are compiled
/// against MSTest.TestFramework 2.2.7 ("Microsoft.VisualStudio.TestPlatform.TestFramework,
/// Version=14.0.0.0"), which can't bind against the MSTest 4.0.2 this project references --
/// MSTest's discoverer silently finds zero tests in any class derived from them, rather than
/// throwing, so the failure mode is "test doesn't appear" and not a build or runtime error.
/// </summary>
public abstract class UiTestBase
{
    protected IPlaywright Playwright_ = null!;
    protected IBrowser Browser = null!;
    protected IPage Page = null!;

    [TestInitialize]
    public async Task TestInitializeAsync()
    {
        Playwright_ = await Playwright.CreateAsync();

        // windows-latest Azure Pipelines agents ship Edge preinstalled, so this needs no
        // separate Playwright browser download in CI. Overridable
        // locally via TestConfig.BrowserChannel -- on some machines Edge intercepts a navigation
        // to a non-2xx response (e.g. a deliberate 404) and Playwright surfaces that as
        // net::ERR_HTTP_RESPONSE_CODE_FAILURE instead of a normal response; switching to
        // Playwright's own bundled Chromium (BrowserChannel = "" in appsettings.Development.json
        // or ATR_PLAYWRIGHT_BROWSER_CHANNEL) avoids it without changing CI's default.
        Browser = await Playwright_.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
        {
            Channel = TestConfig.BrowserChannel,
            Headless = TestConfig.Headless,
        });

        var context = await Browser.NewContextAsync(new BrowserNewContextOptions
        {
            BaseURL = TestConfig.BaseUrl,
            IgnoreHTTPSErrors = true,
        });
        Page = await context.NewPageAsync();
    }

    [TestCleanup]
    public async Task TestCleanupAsync()
    {
        await Browser.CloseAsync();
        Playwright_.Dispose();
    }

    protected static void RequireCredentials()
    {
        if (string.IsNullOrWhiteSpace(TestConfig.LoginEmail) || string.IsNullOrWhiteSpace(TestConfig.LoginPassword))
        {
            Assert.Inconclusive("Set LoginEmail/LoginPassword in appsettings.json (or ATR_PLAYWRIGHT_EMAIL/ATR_PLAYWRIGHT_PASSWORD) to run this test.");
        }
    }

    protected async Task LogInAsync()
    {
        await Page.GotoAsync("/Identity/Account/Login");
        await Page.FillAsync("#Input_Email", TestConfig.LoginEmail);
        await Page.FillAsync("#Input_Password", TestConfig.LoginPassword);
        await Page.ClickAsync("#login-submit");
        await Page.WaitForURLAsync(url => url.Contains("/Dashboard", StringComparison.OrdinalIgnoreCase));
    }
}
