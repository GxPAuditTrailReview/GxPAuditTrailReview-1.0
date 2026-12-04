using AuditTrailReview.Database;
using AuditTrailReview.Engine.Services;
using AuditTrailReview.Model;
using AuditTrailReview.WebApp.Pages.ConfigPanel;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace AuditTrailReview.UnitTest.WebApp.ConfigPanel;

/// <summary>
/// Unit tests for the "Upload Header Mapping" keyword fields on
/// <see cref="RuleBasedReviewEngineModel"/>'s Engine Settings tab: persistence, normalisation,
/// validation, audit logging and export.
/// </summary>
[TestClass]
public class RuleBasedReviewEngineModelKeywordTests
{
    private static ApplicationDbContext CreateContext(string dbName)
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase($"{dbName}_{Guid.NewGuid()}")
            .Options;
        return new ApplicationDbContext(options);
    }

    private static RuleBasedReviewEngineModel CreateModel(ApplicationDbContext ctx)
    {
        var model = new RuleBasedReviewEngineModel(ctx, new AuditTrailService(ctx));
        PageModelTestHelpers.InitializePageContext(model, "reviewer1");
        return model;
    }

    [TestMethod]
    public async Task OnPostSaveSettingsAsync_NoExistingRow_PersistsNormalisedKeywords()
    {
        await using var ctx = CreateContext(nameof(OnPostSaveSettingsAsync_NoExistingRow_PersistsNormalisedKeywords));
        var model = CreateModel(ctx);
        model.Settings = new EngineSettings { UserIdKeywords = " Modifier,\nmodifier , Zeitgeber ", ObjectKeywords = "Gegenstand" };

        await model.OnPostSaveSettingsAsync();

        var saved = await ctx.EngineSettings.SingleAsync();
        Assert.AreEqual("Modifier, Zeitgeber", saved.UserIdKeywords);
        Assert.AreEqual("Gegenstand", saved.ObjectKeywords);
        Assert.IsNull(saved.ReasonKeywords);
    }

    [TestMethod]
    public async Task OnPostSaveSettingsAsync_BlankKeywordList_StoredAsNull()
    {
        await using var ctx = CreateContext(nameof(OnPostSaveSettingsAsync_BlankKeywordList_StoredAsNull));
        var model = CreateModel(ctx);
        model.Settings = new EngineSettings { SourceKeywords = "  \r\n , " };

        await model.OnPostSaveSettingsAsync();

        Assert.IsNull((await ctx.EngineSettings.SingleAsync()).SourceKeywords);
    }

    [TestMethod]
    public async Task OnPostSaveSettingsAsync_ExistingRow_ChangedKeywordLogsOneAuditEntry()
    {
        await using var ctx = CreateContext(nameof(OnPostSaveSettingsAsync_ExistingRow_ChangedKeywordLogsOneAuditEntry));
        ctx.EngineSettings.Add(new EngineSettings { UserIdKeywords = "Modifier" });
        await ctx.SaveChangesAsync();
        var model = CreateModel(ctx);
        model.Settings = new EngineSettings { UserIdKeywords = "Modifier, Zeitgeber" };

        await model.OnPostSaveSettingsAsync();

        var updated = await ctx.EngineSettings.AsNoTracking().SingleAsync();
        Assert.AreEqual("Modifier, Zeitgeber", updated.UserIdKeywords);
        var entries = await ctx.AuditTrail.ToListAsync();
        Assert.AreEqual(1, entries.Count);
        Assert.AreEqual(nameof(EngineSettings.UserIdKeywords), entries.Single().Field);
    }

    [TestMethod]
    public async Task OnPostSaveSettingsAsync_ExistingRow_SameKeywordsDifferentSpacing_LogsNothing()
    {
        await using var ctx = CreateContext(nameof(OnPostSaveSettingsAsync_ExistingRow_SameKeywordsDifferentSpacing_LogsNothing));
        ctx.EngineSettings.Add(new EngineSettings { UserIdKeywords = "Modifier, Zeitgeber" });
        await ctx.SaveChangesAsync();
        var model = CreateModel(ctx);
        model.Settings = new EngineSettings { UserIdKeywords = "Modifier,\n Zeitgeber" };

        await model.OnPostSaveSettingsAsync();

        Assert.AreEqual(0, await ctx.AuditTrail.CountAsync());
    }

    [TestMethod]
    public async Task OnPostSaveSettingsAsync_KeywordTooShort_RejectedAndNothingSaved()
    {
        await using var ctx = CreateContext(nameof(OnPostSaveSettingsAsync_KeywordTooShort_RejectedAndNothingSaved));
        var model = CreateModel(ctx);
        model.Settings = new EngineSettings { UniqueIdentifierKeywords = "ok-name, id" };

        await model.OnPostSaveSettingsAsync();

        Assert.AreEqual(0, await ctx.EngineSettings.CountAsync());
        Assert.IsTrue(model.ModelState.ContainsKey($"Settings.{nameof(EngineSettings.UniqueIdentifierKeywords)}"));
    }

    [TestMethod]
    public async Task OnPostSaveSettingsAsync_KeywordTooShort_ErrorNamesFieldAndKeywordAndReturnsToEngineSettingsTab()
    {
        await using var ctx = CreateContext(nameof(OnPostSaveSettingsAsync_KeywordTooShort_ErrorNamesFieldAndKeywordAndReturnsToEngineSettingsTab));
        var model = CreateModel(ctx);
        model.Settings = new EngineSettings
        {
            UniqueIdentifierKeywords = "ok-name, id",
            UserIdKeywords = "ab, Modifier, xy"
        };

        var result = await model.OnPostSaveSettingsAsync();

        var error = (string?)model.TempData["Error"];
        StringAssert.StartsWith(error, "Invalid settings values.");
        StringAssert.Contains(error, "Upload Header Mapping, Unique identifier: \"id\"");
        StringAssert.Contains(error, "Upload Header Mapping, User: \"ab\", \"xy\"");
        Assert.IsFalse(error!.Contains("Modifier"), "Valid keywords must not be listed as rejected");
        var redirect = (RedirectToPageResult)result;
        Assert.AreEqual("engine-settings", redirect.RouteValues!["ActiveTab"]);
    }

    [TestMethod]
    public async Task OnPostSaveSettingsAsync_OverLongKeyword_ErrorShowsTruncatedKeyword()
    {
        await using var ctx = CreateContext(nameof(OnPostSaveSettingsAsync_OverLongKeyword_ErrorShowsTruncatedKeyword));
        var model = CreateModel(ctx);
        model.Settings = new EngineSettings { ReasonKeywords = new string('x', 300) };

        await model.OnPostSaveSettingsAsync();

        var error = (string?)model.TempData["Error"];
        StringAssert.Contains(error, "Reason: \"" + new string('x', 40) + "...\"");
        Assert.IsFalse(error!.Contains(new string('x', 41)), "A 300-character keyword must not be echoed in full");
        Assert.IsTrue(error!.Length < 250, "A 300-character keyword must not be echoed in full");
    }

    [TestMethod]
    public async Task OnPostSaveSettingsAsync_KeywordTooLong_Rejected()
    {
        await using var ctx = CreateContext(nameof(OnPostSaveSettingsAsync_KeywordTooLong_Rejected));
        var model = CreateModel(ctx);
        model.Settings = new EngineSettings { ReasonKeywords = new string('x', RuleBasedReviewEngineModel.KeywordMaxLength + 1) };

        await model.OnPostSaveSettingsAsync();

        Assert.AreEqual(0, await ctx.EngineSettings.CountAsync());
        Assert.IsFalse(model.ModelState.IsValid);
    }

    /// <summary>
    /// The unit tests call the handlers directly, so they never go through model binding. A
    /// non-nullable [BindProperty] string is implicitly [Required], and the Engine Settings form
    /// posts none of the Audit Trail tab's fields -- which once made every Engine Settings save
    /// fail with "The AuditTrailSubTab field is required." Guard that at the declaration.
    /// </summary>
    [TestMethod]
    public void BindPropertyStrings_NotPostedByEngineSettingsForm_AreNullable()
    {
        var context = new global::System.Reflection.NullabilityInfoContext();

        foreach (var name in new[]
        {
            nameof(RuleBasedReviewEngineModel.AuditTrailSubTab),
            nameof(RuleBasedReviewEngineModel.ActiveTab),
            nameof(RuleBasedReviewEngineModel.AuditTrailRulesSearchTerm),
            nameof(RuleBasedReviewEngineModel.AuditTrailSettingsSearchTerm)
        })
        {
            var property = typeof(RuleBasedReviewEngineModel).GetProperty(name)!;
            Assert.AreEqual(global::System.Reflection.NullabilityState.Nullable,
                context.Create(property).WriteState,
                $"{name} must be nullable, or the Engine Settings save fails with a 'field is required' error");
        }
    }

    [TestMethod]
    public void KeywordFields_CoverAllElevenAttributesWithBuiltInLists()
    {
        var model = CreateModel(CreateContext(nameof(KeywordFields_CoverAllElevenAttributesWithBuiltInLists)));

        Assert.AreEqual(11, RuleBasedReviewEngineModel.KeywordFields.Count);
        foreach (var field in RuleBasedReviewEngineModel.KeywordFields)
            Assert.IsTrue(model.BuiltInKeywords.ContainsKey(field.Name), $"No built-in list for {field.Name}");
    }

    [TestMethod]
    public async Task OnGetExportAllAsync_EngineSettingsSheet_IncludesKeywordRows()
    {
        await using var ctx = CreateContext(nameof(OnGetExportAllAsync_EngineSettingsSheet_IncludesKeywordRows));
        ctx.EngineSettings.Add(new EngineSettings { UserIdKeywords = "Modifier" });
        await ctx.SaveChangesAsync();
        var model = CreateModel(ctx);

        var result = await model.OnGetExportAllAsync();

        var file = (FileContentResult)result;
        using var workbook = new XLWorkbook(new MemoryStream(file.FileContents));
        var sheet = workbook.Worksheet("Engine Settings");
        var userRow = sheet.RowsUsed().Single(r => r.Cell(1).GetString() == "Upload Header Keywords - User");
        Assert.AreEqual("Modifier", userRow.Cell(2).GetString());
        Assert.AreEqual(9 + 11, sheet.RowsUsed().Count() - 1, "9 existing settings + 11 keyword rows");
    }
}
