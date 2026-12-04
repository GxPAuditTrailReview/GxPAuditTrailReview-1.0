using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace AuditTrailReview.UIPlaywrightTest.TestCase;

/// <summary>
/// TC-UI-006: a small CSV, well under the 10 MB synchronous threshold, is processed
/// in-request (ScanModel.OnPostAsync) into a reviewable scan -- no Worker Service, queue, or
/// FTP involved.
/// </summary>
[TestClass]
public class SmallCsvUploadCreatesScanTest : UiTestBase
{
    [TestMethod]
    public async Task SmallCsvUploadProducesReviewableScan()
    {
        RequireCredentials();
        await LogInAsync();

        await Page.GotoAsync("/Scan/Scan");

        var sampleFilePath = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "TestData", "sample-audit-trail.csv");
        await Page.SetInputFilesAsync("#uploadedFileInput", sampleFilePath);
        await Page.ClickAsync("#scanBtn");

        // The scan is processed in-request, which can take well over Playwright's default 30 s
        // on a small remote server, so allow 2 minutes for the redirect to the details page.
        try
        {
            await Page.WaitForURLAsync(
                url => url.Contains("/Scan/Details", StringComparison.OrdinalIgnoreCase),
                new PageWaitForURLOptions { Timeout = 120_000 });
        }
        catch (TimeoutException)
        {
            // Say what the page actually shows (a validation/error message, or still the upload
            // form while the request hangs) instead of a bare timeout.
            string pageText;
            try { pageText = await Page.Locator("body").InnerTextAsync(new LocatorInnerTextOptions { Timeout = 5_000 }); }
            catch (Exception ex) { pageText = $"(could not read page text: {ex.Message})"; }
            pageText = Regex.Replace(pageText, @"\s+", " ").Trim();
            if (pageText.Length > 800) pageText = pageText[..800] + "...";
            Assert.Fail($"Upload did not redirect to /Scan/Details within 2 minutes. Current URL: {Page.Url}. Page text: {pageText}");
        }
        await Assertions.Expect(Page.GetByText("sample-audit-trail.csv")).ToBeVisibleAsync();

        await Page.GotoAsync("/Scan/Index");
        await Assertions.Expect(Page.GetByText("sample-audit-trail.csv").First).ToBeVisibleAsync();
    }
}
