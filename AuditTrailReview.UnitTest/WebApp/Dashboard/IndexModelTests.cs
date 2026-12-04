using AuditTrailReview.Database;
using AuditTrailReview.Model;
using AuditTrailReview.WebApp.Pages.Dashboard;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace AuditTrailReview.UnitTest.WebApp.Dashboard;

/// <summary>Unit tests for <see cref="IndexModel"/> (Pages/Dashboard/Index.cshtml.cs): the "My scans to review / approval" tab paging.</summary>
[TestClass]
public class IndexModelTests
{
    private const string Me = "me";

    private static ApplicationDbContext CreateContext(string dbName)
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase($"{dbName}_{Guid.NewGuid()}")
            .Options;
        return new ApplicationDbContext(options);
    }

    private static IndexModel CreateModel(ApplicationDbContext ctx)
    {
        var model = new IndexModel(ctx, PageModelTestHelpers.CreateUserManager(ctx));
        PageModelTestHelpers.InitializePageContext(model, "reviewer", Me);
        return model;
    }

    /// <summary>Seeds <paramref name="count"/> open scans I review, scan dates ascending with the id.</summary>
    private static async Task SeedToReviewAsync(ApplicationDbContext ctx, int count, bool closed = false, string reviewer = Me)
    {
        for (var i = 1; i <= count; i++)
        {
            var scan = new ScanInfo { ATFileName = $"f{i}.csv", ScanClosed = closed, ScanDate = new DateTime(2026, 1, 1).AddDays(i) };
            ctx.Scan.Add(scan);
            await ctx.SaveChangesAsync();
            ctx.ScanReviewer.Add(new ScanReviewerInfo { ScanId = scan.Id, UserId = reviewer, AddedOnUtc = DateTime.UtcNow });
        }
        await ctx.SaveChangesAsync();
    }

    [TestMethod]
    public async Task OnGetAsync_MoreThanFiveScansToReview_FirstPageHasFiveNewestAndTotalCount()
    {
        await using var ctx = CreateContext(nameof(OnGetAsync_MoreThanFiveScansToReview_FirstPageHasFiveNewestAndTotalCount));
        await SeedToReviewAsync(ctx, 12);
        var model = CreateModel(ctx);

        await model.OnGetAsync();

        Assert.AreEqual(5, model.MyScansToReview.Count);
        Assert.AreEqual(12, model.MyScansToReviewTotal);
        Assert.AreEqual(3, model.ToReviewTotalPages);
        CollectionAssert.AreEqual(new[] { "f12.csv", "f11.csv", "f10.csv", "f9.csv", "f8.csv" },
            model.MyScansToReview.Select(s => s.ATFileName).ToList());
    }

    [TestMethod]
    public async Task OnGetAsync_SecondPage_ReturnsNextFive()
    {
        await using var ctx = CreateContext(nameof(OnGetAsync_SecondPage_ReturnsNextFive));
        await SeedToReviewAsync(ctx, 12);
        var model = CreateModel(ctx);
        model.ToReviewPage = 2;

        await model.OnGetAsync();

        CollectionAssert.AreEqual(new[] { "f7.csv", "f6.csv", "f5.csv", "f4.csv", "f3.csv" },
            model.MyScansToReview.Select(s => s.ATFileName).ToList());
    }

    [TestMethod]
    public async Task OnGetAsync_LastPage_ReturnsRemainder()
    {
        await using var ctx = CreateContext(nameof(OnGetAsync_LastPage_ReturnsRemainder));
        await SeedToReviewAsync(ctx, 12);
        var model = CreateModel(ctx);
        model.ToReviewPage = 3;

        await model.OnGetAsync();

        Assert.AreEqual(2, model.MyScansToReview.Count);
    }

    [TestMethod]
    public async Task OnGetAsync_PageBeyondLastOrBelowOne_IsClamped()
    {
        await using var ctx = CreateContext(nameof(OnGetAsync_PageBeyondLastOrBelowOne_IsClamped));
        await SeedToReviewAsync(ctx, 7);
        var beyond = CreateModel(ctx);
        beyond.ToReviewPage = 99;
        var below = CreateModel(ctx);
        below.ToReviewPage = -4;

        await beyond.OnGetAsync();
        await below.OnGetAsync();

        Assert.AreEqual(2, beyond.ToReviewPage);
        Assert.AreEqual(2, beyond.MyScansToReview.Count);
        Assert.AreEqual(1, below.ToReviewPage);
        Assert.AreEqual(5, below.MyScansToReview.Count);
    }

    [TestMethod]
    public async Task OnGetAsync_FiveOrFewerScans_SinglePage()
    {
        await using var ctx = CreateContext(nameof(OnGetAsync_FiveOrFewerScans_SinglePage));
        await SeedToReviewAsync(ctx, 5);
        var model = CreateModel(ctx);

        await model.OnGetAsync();

        Assert.AreEqual(1, model.ToReviewTotalPages);
        Assert.AreEqual(5, model.MyScansToReview.Count);
    }

    [TestMethod]
    public async Task OnGetAsync_ClosedScansAndOtherUsersScans_NotCounted()
    {
        await using var ctx = CreateContext(nameof(OnGetAsync_ClosedScansAndOtherUsersScans_NotCounted));
        await SeedToReviewAsync(ctx, 3);
        await SeedToReviewAsync(ctx, 4, closed: true);
        await SeedToReviewAsync(ctx, 6, reviewer: "someone-else");
        var model = CreateModel(ctx);

        await model.OnGetAsync();

        Assert.AreEqual(3, model.MyScansToReviewTotal);
        Assert.AreEqual(3, model.MyScansToReview.Count);
    }

    [TestMethod]
    public async Task OnGetAsync_NoScansToReview_EmptyWithOnePage()
    {
        await using var ctx = CreateContext(nameof(OnGetAsync_NoScansToReview_EmptyWithOnePage));
        var model = CreateModel(ctx);

        await model.OnGetAsync();

        Assert.AreEqual(0, model.MyScansToReview.Count);
        Assert.AreEqual(0, model.MyScansToReviewTotal);
        Assert.AreEqual(1, model.ToReviewTotalPages);
    }

    [TestMethod]
    public async Task OnGetAsync_OpenScansPastReviewPeriodEnd_CountedAsOverdue()
    {
        await using var ctx = CreateContext(nameof(OnGetAsync_OpenScansPastReviewPeriodEnd_CountedAsOverdue));
        var now = DateTime.UtcNow;
        ctx.Scan.AddRange(
            new ScanInfo { ATFileName = "overdue1.csv", ReviewPeriodEndUtc = now.AddDays(-1) },
            new ScanInfo { ATFileName = "overdue2.csv", ReviewPeriodEndUtc = now.AddHours(-1), SystemID = 0 },
            new ScanInfo { ATFileName = "due-later.csv", ReviewPeriodEndUtc = now.AddDays(3) },
            new ScanInfo { ATFileName = "closed.csv", ReviewPeriodEndUtc = now.AddDays(-10), ScanClosed = true },
            new ScanInfo { ATFileName = "not-recorded.csv", ReviewPeriodEndUtc = null });
        await ctx.SaveChangesAsync();
        var model = CreateModel(ctx);

        await model.OnGetAsync();

        Assert.AreEqual(2, model.OverdueReviews, "Only open scans with a passed end date are overdue; closed, future and not-recorded ones are not.");
    }

    [TestMethod]
    public async Task OnGetAsync_NoScans_OverdueReviewsIsZero()
    {
        await using var ctx = CreateContext(nameof(OnGetAsync_NoScans_OverdueReviewsIsZero));
        var model = CreateModel(ctx);

        await model.OnGetAsync();

        Assert.AreEqual(0, model.OverdueReviews);
    }
}
