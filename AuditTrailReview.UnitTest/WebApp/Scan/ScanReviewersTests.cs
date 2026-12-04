using AuditTrailReview.Database;
using AuditTrailReview.Engine.Services;
using AuditTrailReview.Model;
using AuditTrailReview.WebApp.Pages.Scan;
using AuditTrailReview.WebApp.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace AuditTrailReview.UnitTest.WebApp.Scan;

/// <summary>
/// Tests for the scan reviewers feature: <see cref="ScanReviewerExtensions.EnsureScanReviewerAsync"/>
/// and DetailsModel's AddReviewer / RemoveReviewer handlers.
/// </summary>
[TestClass]
public class ScanReviewersTests
{
    private static ApplicationDbContext CreateContext(string dbName)
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase($"{dbName}_{Guid.NewGuid()}")
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        return new ApplicationDbContext(options);
    }

    private static DetailsModel CreateModel(ApplicationDbContext ctx, string? userId = "adder")
    {
        var userManager = PageModelTestHelpers.CreateUserManager(ctx);
        var auditTrail = new AuditTrailService(ctx);
        var model = new DetailsModel(ctx, userManager, auditTrail, PageModelTestHelpers.CreateDateTimeDisplayService(ctx),
            new UserActivityLogService(ctx), new FailedLoginLockoutService(userManager, auditTrail),
            new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["OpenAI:ApiKey"] = "sk-test" }).Build());
        PageModelTestHelpers.InitializePageContext(model, "adder", userId);
        return model;
    }

    private static async Task<int> SeedScanAsync(ApplicationDbContext ctx, bool closed = false)
    {
        var scan = new ScanInfo { ATFileName = "a.csv", ScanClosed = closed, ScanDate = DateTime.UtcNow };
        ctx.Scan.Add(scan);
        await ctx.SaveChangesAsync();
        ctx.Entry(scan).State = EntityState.Detached;
        return scan.Id;
    }

    private static async Task<ApplicationUser> SeedUserAsync(ApplicationDbContext ctx, string name)
    {
        var user = new ApplicationUser { UserName = name, Email = name, FirstName = name };
        var um = PageModelTestHelpers.CreateUserManager(ctx);
        await um.CreateAsync(user, "Aa1!aaaa");
        ctx.ChangeTracker.Clear();
        return user;
    }

    [TestMethod]
    public async Task EnsureScanReviewerAsync_NewUser_StagesRow()
    {
        using var ctx = CreateContext(nameof(EnsureScanReviewerAsync_NewUser_StagesRow));

        var added = await ctx.EnsureScanReviewerAsync(1, "u1");
        await ctx.SaveChangesAsync();

        Assert.IsTrue(added);
        Assert.AreEqual(1, await ctx.ScanReviewer.CountAsync(r => r.ScanId == 1 && r.UserId == "u1"));
    }

    [TestMethod]
    public async Task EnsureScanReviewerAsync_Duplicate_DoesNothing()
    {
        using var ctx = CreateContext(nameof(EnsureScanReviewerAsync_Duplicate_DoesNothing));
        await ctx.EnsureScanReviewerAsync(1, "u1");
        await ctx.SaveChangesAsync();

        var added = await ctx.EnsureScanReviewerAsync(1, "u1");
        await ctx.SaveChangesAsync();

        Assert.IsFalse(added);
        Assert.AreEqual(1, await ctx.ScanReviewer.CountAsync());
    }

    [TestMethod]
    public async Task EnsureScanReviewerAsync_NullUser_DoesNothing()
    {
        using var ctx = CreateContext(nameof(EnsureScanReviewerAsync_NullUser_DoesNothing));

        var added = await ctx.EnsureScanReviewerAsync(1, null);

        Assert.IsFalse(added);
        Assert.AreEqual(0, ctx.ChangeTracker.Entries().Count());
    }

    [TestMethod]
    public async Task OnPostAddReviewerAsync_UnknownScan_ReturnsNotFound()
    {
        using var ctx = CreateContext(nameof(OnPostAddReviewerAsync_UnknownScan_ReturnsNotFound));
        var model = CreateModel(ctx);

        var result = await model.OnPostAddReviewerAsync(999);

        Assert.IsInstanceOfType<NotFoundResult>(result);
    }

    [TestMethod]
    public async Task OnPostAddReviewerAsync_ValidUser_AddsReviewerAndLogsAudit()
    {
        using var ctx = CreateContext(nameof(OnPostAddReviewerAsync_ValidUser_AddsReviewerAndLogsAudit));
        var user = await SeedUserAsync(ctx, "bob");
        var scanId = await SeedScanAsync(ctx);
        var model = CreateModel(ctx);
        model.ReviewerUserId = user.Id;

        await model.OnPostAddReviewerAsync(scanId);

        var row = await ctx.ScanReviewer.SingleAsync();
        Assert.AreEqual(scanId, row.ScanId);
        Assert.AreEqual(user.Id, row.UserId);
        Assert.AreEqual("adder", row.AddedByUserId);
        Assert.IsTrue(await ctx.AuditTrail.AnyAsync(e => e.ScanID == scanId && e.ObjectType == "Scan"));
    }

    [TestMethod]
    public async Task OnPostAddReviewerAsync_AlreadyReviewer_DoesNotDuplicate()
    {
        using var ctx = CreateContext(nameof(OnPostAddReviewerAsync_AlreadyReviewer_DoesNotDuplicate));
        var user = await SeedUserAsync(ctx, "bob");
        var scanId = await SeedScanAsync(ctx);
        ctx.ScanReviewer.Add(new ScanReviewerInfo { ScanId = scanId, UserId = user.Id, AddedOnUtc = DateTime.UtcNow });
        await ctx.SaveChangesAsync();
        var model = CreateModel(ctx);
        model.ReviewerUserId = user.Id;

        await model.OnPostAddReviewerAsync(scanId);

        Assert.AreEqual(1, await ctx.ScanReviewer.CountAsync());
    }

    [TestMethod]
    public async Task OnPostAddReviewerAsync_ClosedScan_IsRejected()
    {
        using var ctx = CreateContext(nameof(OnPostAddReviewerAsync_ClosedScan_IsRejected));
        var user = await SeedUserAsync(ctx, "bob");
        var scanId = await SeedScanAsync(ctx, closed: true);
        var model = CreateModel(ctx);
        model.ReviewerUserId = user.Id;

        await model.OnPostAddReviewerAsync(scanId);

        Assert.AreEqual(0, await ctx.ScanReviewer.CountAsync());
        Assert.IsTrue(model.TempData.ContainsKey("Error"));
    }

    [TestMethod]
    public async Task OnPostRemoveReviewerAsync_ExistingReviewer_RemovesAndLogsAudit()
    {
        using var ctx = CreateContext(nameof(OnPostRemoveReviewerAsync_ExistingReviewer_RemovesAndLogsAudit));
        var user = await SeedUserAsync(ctx, "bob");
        var scanId = await SeedScanAsync(ctx);
        ctx.ScanReviewer.Add(new ScanReviewerInfo { ScanId = scanId, UserId = user.Id, AddedOnUtc = DateTime.UtcNow });
        await ctx.SaveChangesAsync();
        var model = CreateModel(ctx);
        model.ReviewerUserId = user.Id;

        await model.OnPostRemoveReviewerAsync(scanId);

        Assert.AreEqual(0, await ctx.ScanReviewer.CountAsync());
        Assert.IsTrue(await ctx.AuditTrail.AnyAsync(e => e.ScanID == scanId));
    }

    [TestMethod]
    public async Task UserScanActivityService_UserIsReviewer_CountsAsActivity()
    {
        using var ctx = CreateContext(nameof(UserScanActivityService_UserIsReviewer_CountsAsActivity));
        ctx.ScanReviewer.Add(new ScanReviewerInfo { ScanId = 1, UserId = "u1", AddedOnUtc = DateTime.UtcNow });
        await ctx.SaveChangesAsync();
        var service = new UserScanActivityService(ctx);

        Assert.IsTrue(await service.HasUploadedScansAsync("u1"));
        CollectionAssert.Contains(((await service.GetUserIdsWithScanActivityAsync(new[] { "u1", "u2" }))).ToList(), "u1");
        Assert.IsFalse(await service.HasUploadedScansAsync("u2"));
    }
}
