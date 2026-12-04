using Microsoft.Playwright;

namespace AuditTrailReview.UIPlaywrightTest.TestCase;

/// <summary>TC-UI-007: an unknown URL returns a clean 404, not an unhandled-exception page.</summary>
[TestClass]
public class UnknownUrlReturnsNotFoundTest : UiTestBase
{
    [TestMethod]
    public async Task UnknownUrlReturnsNotFoundWithoutCrashing()
    {
        var response = await Page.GotoAsync("/this-page-does-not-exist-12345");

        Assert.IsNotNull(response);
        Assert.AreEqual(404, response.Status);

        var body = await Page.ContentAsync();
        Assert.IsFalse(body.Contains("System.Exception", StringComparison.Ordinal),
            "404 response unexpectedly contains an unhandled-exception marker.");
        Assert.IsFalse(body.Contains("at AuditTrailReview.WebApp.", StringComparison.Ordinal),
            "404 response unexpectedly contains a stack trace.");
    }
}
