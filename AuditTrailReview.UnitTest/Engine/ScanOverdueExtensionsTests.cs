using AuditTrailReview.Database;
using AuditTrailReview.Engine.Services;
using AuditTrailReview.Model;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace AuditTrailReview.UnitTest.Engine;

/// <summary>Unit tests for <see cref="ScanOverdueExtensions.WhereOverdue"/>, the single definition of "overdue review".</summary>
[TestClass]
public class ScanOverdueExtensionsTests
{
    private static ApplicationDbContext CreateContext(string dbName)
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase($"{dbName}_{Guid.NewGuid()}")
            .Options;
        return new ApplicationDbContext(options);
    }

    [TestMethod]
    public async Task WhereOverdue_MixedScans_ReturnsOnlyOpenScansPastTheirEnd()
    {
        await using var ctx = CreateContext(nameof(WhereOverdue_MixedScans_ReturnsOnlyOpenScansPastTheirEnd));
        var now = new DateTime(2026, 11, 17, 12, 0, 0, DateTimeKind.Utc);
        ctx.Scan.AddRange(
            new ScanInfo { ATFileName = "past-open", ReviewPeriodEndUtc = now.AddSeconds(-1) },
            new ScanInfo { ATFileName = "past-closed", ReviewPeriodEndUtc = now.AddDays(-1), ScanClosed = true },
            new ScanInfo { ATFileName = "future-open", ReviewPeriodEndUtc = now.AddDays(1) },
            new ScanInfo { ATFileName = "no-end-date", ReviewPeriodEndUtc = null });
        await ctx.SaveChangesAsync();

        var overdue = await ctx.Scan.WhereOverdue(now).Select(s => s.ATFileName).ToListAsync();

        CollectionAssert.AreEqual(new[] { "past-open" }, overdue);
    }

    [TestMethod]
    public async Task WhereOverdue_EndExactlyNow_IsNotYetOverdue()
    {
        await using var ctx = CreateContext(nameof(WhereOverdue_EndExactlyNow_IsNotYetOverdue));
        var now = new DateTime(2026, 11, 17, 12, 0, 0, DateTimeKind.Utc);
        ctx.Scan.Add(new ScanInfo { ATFileName = "boundary", ReviewPeriodEndUtc = now });
        await ctx.SaveChangesAsync();

        Assert.AreEqual(0, await ctx.Scan.WhereOverdue(now).CountAsync());
    }
}
