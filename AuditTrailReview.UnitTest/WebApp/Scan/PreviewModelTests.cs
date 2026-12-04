using AuditTrailReview.Database;
using AuditTrailReview.Model;
using AuditTrailReview.WebApp.Pages.Scan;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace AuditTrailReview.UnitTest.WebApp.Scan;

/// <summary>
/// Unit tests for <see cref="PreviewModel"/> (Pages/Scan/Preview.cshtml.cs). This handler
/// parses an uploaded CSV/XML/JSON file into rows and, from the same posted file, exports the
/// mapped rows to an .xlsx file -- so these tests build a real IFormFile
/// (PageModelTestHelpers.CreateFormFile, backed by Microsoft.AspNetCore.Http.FormFile) rather
/// than a mock, and read the produced workbook back with ClosedXML rather than just checking
/// its byte length. OnPostExportExcelAsync formats its DateTime column via
/// IDateTimeDisplayService (see PageModelTestHelpers.CreateDateTimeDisplayService), so each
/// test gets its own throwaway InMemory ApplicationDbContext, which also supplies the Engine
/// Settings header keywords the export maps with.
/// </summary>
[TestClass]
public class PreviewModelTests
{
    private static PreviewModel CreateModel(EngineSettings? engineSettings = null)
    {
        var context = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);
        if (engineSettings is not null)
        {
            context.EngineSettings.Add(engineSettings);
            context.SaveChanges();
        }
        var model = new PreviewModel(PageModelTestHelpers.CreateDateTimeDisplayService(context), context);
        PageModelTestHelpers.InitializePageContext(model);
        return model;
    }

    // ─── OnPostAsync -- input validation ───────────────────────────────────

    [TestMethod]
    public async Task OnPostAsync_NoFile_ReturnsPageWithoutParsing()
    {
        var model = CreateModel();

        var result = await model.OnPostAsync();

        Assert.IsNotNull(result as PageResult, "Expected a PageResult.");
        Assert.AreEqual(0, model.Rows.Count);
    }

    [TestMethod]
    public async Task OnPostAsync_EmptyFile_ReturnsPageWithoutParsing()
    {
        var model = CreateModel();
        model.CsvFile = PageModelTestHelpers.CreateFormFile("data.csv", string.Empty);

        var result = await model.OnPostAsync();

        Assert.IsNotNull(result as PageResult, "Expected a PageResult.");
        Assert.AreEqual(0, model.Rows.Count);
    }

    [TestMethod]
    public async Task OnPostAsync_UnsupportedExtension_AddsModelErrorAndReturnsPage()
    {
        var model = CreateModel();
        model.CsvFile = PageModelTestHelpers.CreateFormFile("data.txt", "Name,Value\nAlice,100\n");

        var result = await model.OnPostAsync();

        Assert.IsNotNull(result as PageResult, "Expected a PageResult.");
        Assert.IsFalse(model.ModelState.IsValid, "Expected an unsupported-file-type ModelState error.");
        Assert.AreEqual(0, model.Rows.Count);
    }

    // ─── OnPostAsync -- CSV ─────────────────────────────────────────────────

    [TestMethod]
    public async Task OnPostAsync_ValidCsv_ParsesRowsAndHeaders()
    {
        var model = CreateModel();
        model.CsvFile = PageModelTestHelpers.CreateFormFile("data.csv", "Name,Value\nAlice,100\n");

        await model.OnPostAsync();

        CollectionAssert.AreEqual(new[] { "Name", "Value" }, model.Headers);
        Assert.AreEqual(1, model.Rows.Count);
        Assert.AreEqual("Alice", model.Rows[0]["Name"].ToString());
        Assert.AreEqual("100", model.Rows[0]["Value"].ToString());
    }

    [TestMethod]
    public async Task OnPostAsync_CsvWithSemicolonDelimiter_ParsesCorrectly()
    {
        var model = CreateModel();
        model.CsvFile = PageModelTestHelpers.CreateFormFile("data.csv", "Name;Value\nAlice;100\n");

        await model.OnPostAsync();

        Assert.AreEqual(1, model.Rows.Count);
        Assert.AreEqual("Alice", model.Rows[0]["Name"].ToString());
    }

    [TestMethod]
    public async Task OnPostAsync_CsvWithBlankRow_SkipsBlankRow()
    {
        var model = CreateModel();
        model.CsvFile = PageModelTestHelpers.CreateFormFile("data.csv", "Name,Value\nAlice,100\n,\n");

        await model.OnPostAsync();

        Assert.AreEqual(1, model.Rows.Count, "Expected the all-empty row to be skipped.");
    }

    // ─── OnPostAsync -- JSON ────────────────────────────────────────────────

    [TestMethod]
    public async Task OnPostAsync_ValidJsonArray_ParsesRows()
    {
        var model = CreateModel();
        model.CsvFile = PageModelTestHelpers.CreateFormFile("data.json", "[{\"Name\":\"Alice\",\"Value\":100}]");

        await model.OnPostAsync();

        Assert.AreEqual(1, model.Rows.Count);
        Assert.AreEqual("Alice", model.Rows[0]["Name"].ToString());
        Assert.AreEqual("100", model.Rows[0]["Value"].ToString());
    }

    [TestMethod]
    public async Task OnPostAsync_ValidJsonObjectWithArrayProperty_ParsesRows()
    {
        var model = CreateModel();
        model.CsvFile = PageModelTestHelpers.CreateFormFile("data.json", "{\"data\":[{\"Name\":\"Bob\"}]}");

        await model.OnPostAsync();

        Assert.AreEqual(1, model.Rows.Count);
        Assert.AreEqual("Bob", model.Rows[0]["Name"].ToString());
    }

    // ─── OnPostAsync -- XML ─────────────────────────────────────────────────

    [TestMethod]
    public async Task OnPostAsync_ValidXml_ParsesRows()
    {
        var model = CreateModel();
        model.CsvFile = PageModelTestHelpers.CreateFormFile("data.xml", "<Root><Row><Name>Alice</Name><Value>100</Value></Row></Root>");

        await model.OnPostAsync();

        Assert.AreEqual(1, model.Rows.Count);
        Assert.AreEqual("Alice", model.Rows[0]["Name"].ToString());
        Assert.AreEqual("100", model.Rows[0]["Value"].ToString());
    }

    // ─── OnPostAsync -- display only ─────────────────────────────────────────

    [TestMethod]
    public async Task OnPostAsync_ValidFile_ShowsRowsWithoutMapping()
    {
        // Preview shows the file's own columns; mapping happens only in the export (and a scan).
        var model = CreateModel();
        model.CsvFile = PageModelTestHelpers.CreateFormFile("data.csv", "Name,Value\nAlice,100\n");

        await model.OnPostAsync();

        Assert.AreEqual(1, model.Rows.Count);
        Assert.AreEqual(0, model.MappedRows.Count);
    }

    // ─── OnPostExportExcel ──────────────────────────────────────────────────

    private static IXLWorksheet ReadSheet(IActionResult result)
    {
        var fileResult = result as FileContentResult;
        Assert.IsNotNull(fileResult, "Expected a FileContentResult.");
        var workbook = new XLWorkbook(new MemoryStream(fileResult!.FileContents));
        return workbook.Worksheet("Audit Trail");
    }

    [TestMethod]
    public async Task OnPostExportExcel_NoFile_ReturnsPage()
    {
        var model = CreateModel();

        var result = await model.OnPostExportExcelAsync();

        Assert.IsNotNull(result as PageResult, "Expected a PageResult.");
    }

    [TestMethod]
    public async Task OnPostExportExcel_UnsupportedExtension_AddsModelErrorAndReturnsPage()
    {
        var model = CreateModel();
        model.CsvFile = PageModelTestHelpers.CreateFormFile("data.txt", "User,Reason\njsmith,x\n");

        var result = await model.OnPostExportExcelAsync();

        Assert.IsNotNull(result as PageResult, "Expected a PageResult.");
        Assert.IsFalse(model.ModelState.IsValid);
    }

    [TestMethod]
    public async Task OnPostExportExcel_HeaderOnlyFile_AddsModelErrorAndReturnsPage()
    {
        var model = CreateModel();
        model.CsvFile = PageModelTestHelpers.CreateFormFile("data.csv", "User,Reason\n");

        var result = await model.OnPostExportExcelAsync();

        Assert.IsNotNull(result as PageResult, "Expected a PageResult.");
        Assert.IsFalse(model.ModelState.IsValid, "Expected a 'no rows to export' error.");
    }

    [TestMethod]
    public async Task OnPostExportExcel_ValidFile_ReturnsExcelFileWithExpectedHeadersAndMappedData()
    {
        var model = CreateModel();
        model.CsvFile = PageModelTestHelpers.CreateFormFile("data.csv",
            "Timestamp,User,Old Value,New Value,Reason\n2026-01-15T10:30:00Z,jsmith,old,new,correction\n");

        var result = await model.OnPostExportExcelAsync();

        var fileResult = result as FileContentResult;
        Assert.IsNotNull(fileResult, "Expected a FileContentResult.");
        Assert.AreEqual("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileResult!.ContentType);
        StringAssert.StartsWith(fileResult.FileDownloadName, "AuditTrail_");
        StringAssert.EndsWith(fileResult.FileDownloadName, ".xlsx");
        var ws = ReadSheet(result);
        Assert.AreEqual("DateTime", ws.Cell(1, 1).GetString());
        Assert.AreEqual("User name", ws.Cell(1, 2).GetString());
        Assert.AreNotEqual(string.Empty, ws.Cell(2, 1).GetString(), "Expected the timestamp to be mapped and formatted.");
        Assert.AreEqual("jsmith", ws.Cell(2, 2).GetString());
        Assert.AreEqual("old", ws.Cell(2, 3).GetString());
        Assert.AreEqual("new", ws.Cell(2, 4).GetString());
        Assert.AreEqual("correction", ws.Cell(2, 5).GetString());
    }

    [TestMethod]
    public async Task OnPostExportExcel_CustomUserKeyword_MapsOtherwiseUnknownHeader()
    {
        var model = CreateModel(new EngineSettings { UserIdKeywords = "Modifier" });
        model.CsvFile = PageModelTestHelpers.CreateFormFile("data.csv", "Modifier,Reason\nsvc-batch,x\n");

        var ws = ReadSheet(await model.OnPostExportExcelAsync());

        Assert.AreEqual("svc-batch", ws.Cell(2, 2).GetString());
    }

    [TestMethod]
    public async Task OnPostExportExcel_UserIdLooksLikePersonalName_FlagsFinding()
    {
        var model = CreateModel();
        model.CsvFile = PageModelTestHelpers.CreateFormFile("data.csv", "User,Reason\nAdrian,x\n");

        var ws = ReadSheet(await model.OnPostExportExcelAsync());

        Assert.AreEqual("Name should be not login", ws.Cell(2, 6).GetString());
    }

    [TestMethod]
    public async Task OnPostExportExcel_UserIdNotAName_NoFinding()
    {
        var model = CreateModel();
        model.CsvFile = PageModelTestHelpers.CreateFormFile("data.csv", "User,Reason\nsvc-integration-account,x\n");

        var ws = ReadSheet(await model.OnPostExportExcelAsync());

        Assert.AreEqual(string.Empty, ws.Cell(2, 6).GetString());
    }
}
