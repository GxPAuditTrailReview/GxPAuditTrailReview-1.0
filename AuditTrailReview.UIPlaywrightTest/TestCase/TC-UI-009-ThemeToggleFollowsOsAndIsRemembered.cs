using Microsoft.Playwright;

namespace AuditTrailReview.UIPlaywrightTest.TestCase;

/// <summary>
/// TC-UI-009: the light/dark theme (NFR-045) defaults to the OS colour scheme, the navbar
/// toggle switches it, and an explicit choice survives a reload and overrides the OS setting.
/// Runs on the sign-in page, so it needs no credentials. Uses its own browser contexts
/// (not Page) because the OS preference is a per-context ColorScheme emulation and each
/// context starts with empty localStorage, i.e. no saved choice.
/// </summary>
[TestClass]
public class ThemeToggleFollowsOsAndIsRememberedTest : UiTestBase
{
    [TestMethod]
    public async Task ThemeFollowsOsPreferenceAndToggleIsRemembered()
    {
        var html = (IPage p) => p.Locator("html");

        // Dark OS preference, no saved choice: dark theme, button offers light.
        var darkContext = await NewContextAsync(ColorScheme.Dark);
        var darkPage = await darkContext.NewPageAsync();
        await darkPage.GotoAsync("/Identity/Account/Login");
        await Assertions.Expect(html(darkPage)).ToHaveAttributeAsync("data-bs-theme", "dark");
        await Assertions.Expect(darkPage.Locator("#themeToggle")).ToHaveAttributeAsync("aria-label", "Switch to light mode");
        await darkContext.CloseAsync();

        // Light OS preference, no saved choice: light theme, button offers dark.
        var lightContext = await NewContextAsync(ColorScheme.Light);
        var page = await lightContext.NewPageAsync();
        await page.GotoAsync("/Identity/Account/Login");
        await Assertions.Expect(html(page)).ToHaveAttributeAsync("data-bs-theme", "light");
        await Assertions.Expect(page.Locator("#themeToggle")).ToHaveAttributeAsync("aria-label", "Switch to dark mode");

        // Toggle to dark: applied at once and saved in this browser.
        await page.ClickAsync("#themeToggle");
        await Assertions.Expect(html(page)).ToHaveAttributeAsync("data-bs-theme", "dark");
        await Assertions.Expect(page.Locator("#themeToggle")).ToHaveAttributeAsync("aria-label", "Switch to light mode");
        Assert.AreEqual("dark", await page.EvaluateAsync<string?>("() => localStorage.getItem('atr-theme')"));

        // The saved choice wins over the (still light) OS preference after a reload.
        await page.ReloadAsync();
        await Assertions.Expect(html(page)).ToHaveAttributeAsync("data-bs-theme", "dark");

        // Toggle back to light.
        await page.ClickAsync("#themeToggle");
        await Assertions.Expect(html(page)).ToHaveAttributeAsync("data-bs-theme", "light");
        Assert.AreEqual("light", await page.EvaluateAsync<string?>("() => localStorage.getItem('atr-theme')"));
        await lightContext.CloseAsync();
    }

    private Task<IBrowserContext> NewContextAsync(ColorScheme colorScheme) =>
        Browser.NewContextAsync(new BrowserNewContextOptions
        {
            BaseURL = TestConfig.BaseUrl,
            IgnoreHTTPSErrors = true,
            ColorScheme = colorScheme,
        });
}
