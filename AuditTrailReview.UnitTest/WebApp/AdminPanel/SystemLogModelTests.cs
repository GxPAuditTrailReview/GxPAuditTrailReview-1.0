using AuditTrailReview.Database;
using AuditTrailReview.Model;
using AuditTrailReview.WebApp.Pages.AdminPanel.SystemLog;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace AuditTrailReview.UnitTest.WebApp.AdminPanel;

/// <summary>
/// Unit tests for the read-only system log viewer (FR-049): Pages/AdminPanel/SystemLog/Index and
/// Details. InMemory ApplicationDbContext, same pattern as Log/UserLoginModelTests.
/// </summary>
[TestClass]
public class SystemLogModelTests
{
    private static ApplicationDbContext CreateContext(string dbName)
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase($"{dbName}_{Guid.NewGuid()}")
            .Options;
        return new ApplicationDbContext(options);
    }

    private static IConfiguration CreateConfiguration(string? provider = null)
    {
        var values = new Dictionary<string, string?>();
        if (provider is not null)
            values["Database:Provider"] = provider;
        return new ConfigurationBuilder().AddInMemoryCollection(values).Build();
    }

    private static IndexModel CreateIndexModel(ApplicationDbContext ctx, string? provider = null)
    {
        var model = new IndexModel(ctx, CreateConfiguration(provider));
        PageModelTestHelpers.InitializePageContext(model, "admin", roles: "Admin");
        return model;
    }

    private static DetailsModel CreateDetailsModel(ApplicationDbContext ctx, string? provider = null)
    {
        var model = new DetailsModel(ctx, CreateConfiguration(provider));
        PageModelTestHelpers.InitializePageContext(model, "admin", roles: "Admin");
        return model;
    }

    private static ApplicationLog Entry(
        DateTime timeStamp,
        string level = "Error",
        string? application = "AuditTrailReview.WebApp",
        string? errorCode = "ATR-1000",
        string? correlationId = null,
        string? message = "Something failed",
        string? sourceContext = "AuditTrailReview.Engine.Something",
        string? exception = null) => new()
    {
        TimeStamp = timeStamp,
        Level = level,
        Application = application,
        ErrorCode = errorCode,
        CorrelationId = correlationId,
        Message = message,
        SourceContext = sourceContext,
        Exception = exception
    };

    private static DateTime Day(int day, int hour = 12) => new(2026, 11, day, hour, 0, 0, DateTimeKind.Utc);

    // ─── Index: listing and paging ──────────────────────────────────────────

    [TestMethod]
    public async Task OnGetAsync_NoFilters_ReturnsNewestFirstPaged()
    {
        await using var ctx = CreateContext(nameof(OnGetAsync_NoFilters_ReturnsNewestFirstPaged));
        for (var i = 1; i <= IndexModel.PageSize + 5; i++)
            ctx.ApplicationLog.Add(Entry(Day(1).AddMinutes(i), message: $"m{i}"));
        await ctx.SaveChangesAsync();
        var model = CreateIndexModel(ctx);

        await model.OnGetAsync();

        Assert.IsTrue(model.IsAvailable);
        Assert.AreEqual(IndexModel.PageSize + 5, model.TotalCount);
        Assert.AreEqual(2, model.TotalPages);
        Assert.AreEqual(IndexModel.PageSize, model.Entries.Count);
        Assert.AreEqual($"m{IndexModel.PageSize + 5}", model.Entries[0].Message, "Newest entry must come first.");
    }

    [TestMethod]
    public async Task OnGetAsync_PageNumberOutOfRange_ClampsToLastPage()
    {
        await using var ctx = CreateContext(nameof(OnGetAsync_PageNumberOutOfRange_ClampsToLastPage));
        for (var i = 1; i <= IndexModel.PageSize + 3; i++)
            ctx.ApplicationLog.Add(Entry(Day(1).AddMinutes(i)));
        await ctx.SaveChangesAsync();
        var model = CreateIndexModel(ctx);
        model.PageNumber = 99;

        await model.OnGetAsync();

        Assert.AreEqual(2, model.PageNumber);
        Assert.AreEqual(3, model.Entries.Count);
    }

    [TestMethod]
    public async Task OnGetAsync_EmptyTable_ReturnsSinglePageWithNoEntries()
    {
        await using var ctx = CreateContext(nameof(OnGetAsync_EmptyTable_ReturnsSinglePageWithNoEntries));
        var model = CreateIndexModel(ctx);

        await model.OnGetAsync();

        Assert.AreEqual(0, model.TotalCount);
        Assert.AreEqual(1, model.TotalPages);
        Assert.AreEqual(1, model.PageNumber);
        Assert.AreEqual(0, model.Entries.Count);
    }

    [TestMethod]
    public async Task OnGetAsync_ListRows_DoNotIncludeExceptionTextAndTruncateLongMessages()
    {
        await using var ctx = CreateContext(nameof(OnGetAsync_ListRows_DoNotIncludeExceptionTextAndTruncateLongMessages));
        ctx.ApplicationLog.Add(Entry(Day(1), message: new string('x', IndexModel.MessagePreviewLength + 50),
            exception: "System.InvalidOperationException: boom\n   at Some.Stack.Trace()"));
        await ctx.SaveChangesAsync();
        var model = CreateIndexModel(ctx);

        await model.OnGetAsync();

        var row = model.Entries.Single();
        Assert.IsTrue(row.HasException);
        Assert.AreEqual(IndexModel.MessagePreviewLength + 1, row.Message!.Length, "Message is cut to the preview length plus an ellipsis.");
        Assert.IsFalse(typeof(SystemLogRow).GetProperties().Any(p => p.Name is "Exception" or "Properties"),
            "List rows must not carry Exception or Properties.");
    }

    [TestMethod]
    public async Task OnGetAsync_Always_ListsDistinctApplicationsForFilter()
    {
        await using var ctx = CreateContext(nameof(OnGetAsync_Always_ListsDistinctApplicationsForFilter));
        ctx.ApplicationLog.Add(Entry(Day(1), application: "AuditTrailReview.WebApp"));
        ctx.ApplicationLog.Add(Entry(Day(2), application: "AuditTrailReview.WebApp"));
        ctx.ApplicationLog.Add(Entry(Day(3), application: "AuditTrailReview.IntegrationHub.WorkerService"));
        ctx.ApplicationLog.Add(Entry(Day(4), application: null));
        await ctx.SaveChangesAsync();
        var model = CreateIndexModel(ctx);

        await model.OnGetAsync();

        CollectionAssert.AreEqual(
            new[] { "AuditTrailReview.IntegrationHub.WorkerService", "AuditTrailReview.WebApp" },
            model.Applications.ToArray());
    }

    // ─── Index: filters ─────────────────────────────────────────────────────

    [TestMethod]
    public async Task OnGetAsync_LevelFilter_ReturnsOnlyThatLevel()
    {
        await using var ctx = CreateContext(nameof(OnGetAsync_LevelFilter_ReturnsOnlyThatLevel));
        ctx.ApplicationLog.Add(Entry(Day(1), level: "Warning"));
        ctx.ApplicationLog.Add(Entry(Day(2), level: "Error"));
        ctx.ApplicationLog.Add(Entry(Day(3), level: "Fatal"));
        await ctx.SaveChangesAsync();
        var model = CreateIndexModel(ctx);
        model.Level = "Warning";

        await model.OnGetAsync();

        Assert.AreEqual(1, model.TotalCount);
        Assert.AreEqual("Warning", model.Entries.Single().Level);
    }

    [TestMethod]
    public async Task OnGetAsync_ApplicationFilter_ReturnsOnlyThatApplication()
    {
        await using var ctx = CreateContext(nameof(OnGetAsync_ApplicationFilter_ReturnsOnlyThatApplication));
        ctx.ApplicationLog.Add(Entry(Day(1), application: "AuditTrailReview.WebApp"));
        ctx.ApplicationLog.Add(Entry(Day(2), application: "AuditTrailReview.IntegrationHub.API"));
        await ctx.SaveChangesAsync();
        var model = CreateIndexModel(ctx);
        model.Application = "AuditTrailReview.IntegrationHub.API";

        await model.OnGetAsync();

        Assert.AreEqual("AuditTrailReview.IntegrationHub.API", model.Entries.Single().Application);
    }

    [TestMethod]
    public async Task OnGetAsync_ErrorCodePrefix_ReturnsMatchingCodes()
    {
        await using var ctx = CreateContext(nameof(OnGetAsync_ErrorCodePrefix_ReturnsMatchingCodes));
        ctx.ApplicationLog.Add(Entry(Day(1), errorCode: "ATR-4001"));
        ctx.ApplicationLog.Add(Entry(Day(2), errorCode: "ATR-4002"));
        ctx.ApplicationLog.Add(Entry(Day(3), errorCode: "ATR-5001"));
        ctx.ApplicationLog.Add(Entry(Day(4), errorCode: null));
        await ctx.SaveChangesAsync();
        var model = CreateIndexModel(ctx);
        model.ErrorCode = " ATR-4 ";

        await model.OnGetAsync();

        CollectionAssert.AreEquivalent(new[] { "ATR-4001", "ATR-4002" }, model.Entries.Select(e => e.ErrorCode).ToArray());
    }

    [TestMethod]
    public async Task OnGetAsync_CorrelationIdFilter_ReturnsExactMatchesOnly()
    {
        await using var ctx = CreateContext(nameof(OnGetAsync_CorrelationIdFilter_ReturnsExactMatchesOnly));
        ctx.ApplicationLog.Add(Entry(Day(1), correlationId: "0HN8ABC:00000001"));
        ctx.ApplicationLog.Add(Entry(Day(2), correlationId: "0HN8ABC:00000001"));
        ctx.ApplicationLog.Add(Entry(Day(3), correlationId: "0HN8ABC:00000002"));
        await ctx.SaveChangesAsync();
        var model = CreateIndexModel(ctx);
        model.CorrelationId = "0HN8ABC:00000001";

        await model.OnGetAsync();

        Assert.AreEqual(2, model.TotalCount);
        Assert.IsTrue(model.Entries.All(e => e.CorrelationId == "0HN8ABC:00000001"));
    }

    [TestMethod]
    public async Task OnGetAsync_DateRange_IncludesWholeToDay()
    {
        await using var ctx = CreateContext(nameof(OnGetAsync_DateRange_IncludesWholeToDay));
        ctx.ApplicationLog.Add(Entry(Day(9, 23), message: "before"));
        ctx.ApplicationLog.Add(Entry(Day(10, 0), message: "from-start"));
        ctx.ApplicationLog.Add(Entry(new DateTime(2026, 11, 12, 23, 59, 59, DateTimeKind.Utc), message: "to-end"));
        ctx.ApplicationLog.Add(Entry(Day(13, 0), message: "after"));
        await ctx.SaveChangesAsync();
        var model = CreateIndexModel(ctx);
        model.From = new DateTime(2026, 11, 10);
        model.To = new DateTime(2026, 11, 12);

        await model.OnGetAsync();

        CollectionAssert.AreEquivalent(new[] { "from-start", "to-end" }, model.Entries.Select(e => e.Message).ToArray());
    }

    [TestMethod]
    public async Task OnGetAsync_SearchTerm_MatchesMessageOrSourceContext()
    {
        await using var ctx = CreateContext(nameof(OnGetAsync_SearchTerm_MatchesMessageOrSourceContext));
        ctx.ApplicationLog.Add(Entry(Day(1), message: "Ftp connection refused", sourceContext: "A"));
        ctx.ApplicationLog.Add(Entry(Day(2), message: "other", sourceContext: "AuditTrailReview.Engine.FtpFileCheckerService"));
        ctx.ApplicationLog.Add(Entry(Day(3), message: "unrelated", sourceContext: "B"));
        await ctx.SaveChangesAsync();
        var model = CreateIndexModel(ctx);
        // Same case on purpose: InMemory Contains is case-sensitive, SQL Server (CI collation) is not.
        model.SearchTerm = "Ftp";

        await model.OnGetAsync();

        Assert.AreEqual(2, model.TotalCount);
    }

    [TestMethod]
    public void FilterRouteValues_WithFilters_ContainsOnlySetValues()
    {
        using var ctx = CreateContext(nameof(FilterRouteValues_WithFilters_ContainsOnlySetValues));
        var model = CreateIndexModel(ctx);
        model.Level = "Error";
        model.To = new DateTime(2026, 11, 12);
        model.SearchTerm = "  ";

        var values = model.FilterRouteValues();

        Assert.AreEqual(2, values.Count);
        Assert.AreEqual("Error", values["Level"]);
        Assert.AreEqual("2026-11-12", values["To"]);
        Assert.IsTrue(model.HasFilters);
    }

    // ─── Provider gap ───────────────────────────────────────────────────────

    [TestMethod]
    [DataRow("Postgres")]
    [DataRow("Sqlite")]
    public async Task OnGetAsync_NonSqlServerProvider_SkipsQueryAndFlagsUnavailable(string provider)
    {
        await using var ctx = CreateContext(nameof(OnGetAsync_NonSqlServerProvider_SkipsQueryAndFlagsUnavailable));
        ctx.ApplicationLog.Add(Entry(Day(1)));
        await ctx.SaveChangesAsync();
        var model = CreateIndexModel(ctx, provider);

        await model.OnGetAsync();

        Assert.IsFalse(model.IsAvailable);
        Assert.AreEqual(0, model.Entries.Count);
        Assert.AreEqual(0, model.TotalCount);
    }

    [TestMethod]
    [DataRow(null, true)]
    [DataRow("SqlServer", true)]
    [DataRow("Postgres", false)]
    [DataRow("Sqlite", false)]
    public void IsSystemLogAvailable_Provider_MatchesSqlServerOnly(string? provider, bool expected)
    {
        Assert.AreEqual(expected, IndexModel.IsSystemLogAvailable(CreateConfiguration(provider)));
    }

    // ─── Details ────────────────────────────────────────────────────────────

    [TestMethod]
    public async Task Details_OnGetAsync_ExistingId_LoadsFullEntry()
    {
        await using var ctx = CreateContext(nameof(Details_OnGetAsync_ExistingId_LoadsFullEntry));
        var entry = Entry(Day(1), exception: "System.Exception: boom", correlationId: "ref-1");
        entry.Properties = "<properties><property key='ErrorCode'>ATR-1000</property></properties>";
        ctx.ApplicationLog.Add(entry);
        await ctx.SaveChangesAsync();
        var model = CreateDetailsModel(ctx);

        var result = await model.OnGetAsync(entry.Id);

        Assert.IsInstanceOfType(result, typeof(PageResult));
        Assert.AreEqual("System.Exception: boom", model.Entry.Exception);
        Assert.AreEqual(entry.Properties, model.Entry.Properties);
        Assert.AreEqual("ref-1", model.Entry.CorrelationId);
    }

    [TestMethod]
    public async Task Details_OnGetAsync_UnknownId_ReturnsNotFound()
    {
        await using var ctx = CreateContext(nameof(Details_OnGetAsync_UnknownId_ReturnsNotFound));
        var model = CreateDetailsModel(ctx);

        Assert.IsInstanceOfType(await model.OnGetAsync(12345), typeof(NotFoundResult));
        Assert.IsInstanceOfType(await model.OnGetAsync(null), typeof(NotFoundResult));
    }

    [TestMethod]
    public async Task Details_OnGetAsync_PostgresProvider_ReturnsNotFound()
    {
        await using var ctx = CreateContext(nameof(Details_OnGetAsync_PostgresProvider_ReturnsNotFound));
        var entry = Entry(Day(1));
        ctx.ApplicationLog.Add(entry);
        await ctx.SaveChangesAsync();
        var model = CreateDetailsModel(ctx, "Postgres");

        Assert.IsInstanceOfType(await model.OnGetAsync(entry.Id), typeof(NotFoundResult));
    }

    // ─── Authorization ──────────────────────────────────────────────────────

    [TestMethod]
    [DataRow(typeof(IndexModel))]
    [DataRow(typeof(DetailsModel))]
    public void SystemLogPages_Authorize_RequireAdminOnly(Type pageModel)
    {
        var roles = pageModel.GetCustomAttributes(typeof(AuthorizeAttribute), inherit: true)
            .Cast<AuthorizeAttribute>()
            .SelectMany(a => (a.Roles ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .ToArray();

        CollectionAssert.AreEqual(new[] { "Admin" }, roles,
            $"{pageModel.Name} shows stack traces and must be Admin only (not Super User or User).");
    }
}
