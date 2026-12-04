using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using AuditTrailReview.Model;
using ClosedXML.Excel;

namespace AuditTrailReview.WebApp.Pages.Scan
{
    /// <summary>
    /// Builds the "Review report" download on Scan/Details: a single worksheet with everything
    /// needed to file a periodic review (scan and system data, finding counts, signatures,
    /// potential findings, AI analysis, the scan's own audit trail). The page is set up to
    /// print, and the sheet and workbook structure are protected.
    /// </summary>
    /// <remarks>
    /// Uses ClosedXML (MIT), which was already a dependency for "Export to Excel". QuestPDF
    /// (revenue-limited community licence) and iText (AGPL) were deliberately not used.
    ///
    /// The protection password is random per file and never stored or shown, because the
    /// report is meant to be read-only. Excel sheet protection only stops accidental edits.
    /// It is not tamper-proof (the data can be copied, and the protection removed with
    /// third-party tools), so the scan record in the application remains the authoritative
    /// signed record. The report says this in its closing note and its page footer.
    ///
    /// Merged cells in a data row do not auto-fit their height in Excel, so every row's
    /// height is estimated here from text length and column width (<see cref="FitRowHeight"/>).
    /// Without that, wrapped text in the merged Reason/Finding/Conclusion cells would be cut off.
    /// </remarks>
    public static class ScanReviewReportWorkbook
    {
        public const string SheetName = "Review Report";

        // 12 grid columns, sized for the widest table (Potential findings). Every other table
        // spans groups of these columns, so the page stays exactly one grid wide.
        private static readonly double[] ColumnWidths = [12, 17, 14, 18, 12, 18, 18, 30, 15, 24, 14, 17];
        private const int LastColumn = 12;

        private const double FontSize = 9;
        private const double LineHeight = 12;      // points per line of 9pt Calibri
        private static readonly XLColor SectionFill = XLColor.FromHtml("#1F3864");
        private static readonly XLColor HeaderFill  = XLColor.FromHtml("#D9E1F2");
        private static readonly XLColor LabelFill   = XLColor.FromHtml("#F2F2F2");

        private sealed record Col(string Header, int Span);

        /// <param name="formatDate">Formats a UTC timestamp for display (IDateTimeDisplayService.FormatAsync),
        /// so dates match the Details page.</param>
        /// <param name="scanUrl">Absolute link to this scan's Details page (the same address the
        /// page's "Copy link" button copies), shown as a clickable link so a reader can go from
        /// the report back to the application. When null, the plain scan ID is shown instead.</param>
        public static async Task<byte[]> BuildAsync(
            ScanReportData data, string? generatedBy, DateTime generatedAtUtc, Func<DateTime?, Task<string>> formatDate,
            string? scanUrl = null)
        {
            var scan = data.Scan;

            using var workbook = new XLWorkbook();
            // Defaults go on the workbook (the Normal style), NOT on ws.Style: a whole-sheet style
            // writes every row and column as formatted, which made Excel treat all 1,048,576 rows
            // as used (page breaks past row 1,000,000) and left the cells unlocked under protection.
            workbook.Style.Font.FontName = "Calibri";
            workbook.Style.Font.FontSize = FontSize;
            workbook.Style.Alignment.Vertical = XLAlignmentVerticalValues.Top;
            workbook.Style.Alignment.WrapText = true;
            var ws = workbook.Worksheets.Add(SheetName);
            for (int c = 1; c <= LastColumn; c++)
                ws.Column(c).Width = ColumnWidths[c - 1];

            var generatedAtText = await formatDate(generatedAtUtc);
            int row = 1;

            // --- Title ---
            var title = ws.Range(row, 1, row, LastColumn).Merge();
            title.Value = "Audit Trail Review – Review & Approval Report";
            title.Style.Font.FontSize = 16;
            title.Style.Font.Bold = true;
            ws.Row(row).Height = 24;
            row++;
            var subtitle = ws.Range(row, 1, row, LastColumn).Merge();
            subtitle.Value = $"Scan #{scan.Id} · Generated {generatedAtText} by {generatedBy ?? "unknown user"}";
            subtitle.Style.Font.Italic = true;
            subtitle.Style.Font.FontColor = XLColor.DimGray;
            row += 2;

            // --- Scan & system ---
            row = WriteSection(ws, row, "Scan & system");
            var hasSystem = scan.SystemID != 0 && scan.System != null;
            // The link text is the full address rather than just "#id", so it is still usable
            // on a printed copy; in Excel it is clickable (hyperlinks work on the protected
            // sheet because selecting locked cells is allowed).
            var hasLink = Uri.TryCreate(scanUrl, UriKind.Absolute, out var scanUri)
                          && (scanUri.Scheme == Uri.UriSchemeHttps || scanUri.Scheme == Uri.UriSchemeHttp);
            row = WriteKeyValuePair(ws, row,
                (hasLink ? "Link to scan" : "Scan ID", hasLink ? scanUri!.AbsoluteUri : scan.Id.ToString()),
                ("Status", scan.ScanClosed ? "Reviewed & Approved" : "Under Review"));
            if (hasLink)
            {
                var linkCell = ws.Cell(row - 1, 3);
                linkCell.SetHyperlink(new XLHyperlink(scanUri!));
                linkCell.Style.Font.FontColor = XLColor.Blue;
                linkCell.Style.Font.Underline = XLFontUnderlineValues.Single;
            }
            row = WriteKeyValuePair(ws, row,
                ("System ID", hasSystem ? scan.System!.SystemPrefixID : "No system assigned"),
                ("System name", hasSystem ? scan.System!.SystemName : ""));
            row = WriteKeyValuePair(ws, row,
                ("Risk class", scan.System?.RiskClass?.ToString() ?? "Not assessed"),
                ("GxP impact", scan.System?.GxpImpact?.ToString() ?? "Not assessed"));
            row = WriteKeyValuePair(ws, row,
                ("File", scan.ATFileName),
                ("Scan date", await formatDate(scan.ScanDate)));
            row = WriteKeyValuePair(ws, row,
                ("Review period end", scan.ReviewPeriodEndUtc.HasValue ? await formatDate(scan.ReviewPeriodEndUtc) : "Not recorded"),
                ("Signatures", data.Signatures.Count.ToString()));
            row = WriteKeyValueWide(ws, row, "Review conclusion",
                string.IsNullOrWhiteSpace(scan.ReviewConclusion) ? "Not recorded" : scan.ReviewConclusion);
            row++;

            // --- Summary counts ---
            row = WriteSection(ws, row, "Summary");
            var summaryCols = new[] { new Col("Metric", 4), new Col("Count", 2) };
            row = WriteTableHeader(ws, row, summaryCols);
            var findings = data.PotentialFindings;
            var summaryRows = new List<(string, string)>
            {
                ("Audit-trail records scanned", data.ScanResults.Count.ToString()),
                ("Potential findings", findings.Count.ToString()),
                ("   Reviewed as False positive", findings.Count(f => f.ReviewStatus == FindingReviewStatus.FalsePositive).ToString()),
                ("   Reviewed as Investigation required", findings.Count(f => f.ReviewStatus == FindingReviewStatus.InvestigationRequired).ToString()),
                ("   Reviewed as Deviation", findings.Count(f => f.ReviewStatus == FindingReviewStatus.Deviation).ToString()),
                ("   Not reviewed yet", findings.Count(f => f.ReviewStatus == null).ToString()),
            };
            foreach (var (metric, count) in summaryRows)
                row = WriteTableRow(ws, row, summaryCols, [metric, count]);
            row++;

            // --- Signatures ---
            row = WriteSection(ws, row, $"Signatures ({data.Signatures.Count})");
            var sigCols = new[]
            {
                new Col("User", 2), new Col("Role", 1), new Col("Reason", 4), new Col("Signed at", 2),
                new Col("Risk class at signing", 1), new Col("GxP impact at signing", 2)
            };
            if (data.Signatures.Count == 0)
                row = WriteEmptyNote(ws, row, "This scan has not been signed yet.");
            else
            {
                row = WriteTableHeader(ws, row, sigCols);
                foreach (var sig in data.Signatures)
                    row = WriteTableRow(ws, row, sigCols,
                    [
                        sig.UserName, sig.Role, sig.Reason, await formatDate(sig.Timestamp),
                        sig.SystemRiskClass?.ToString() ?? "Not assessed",
                        sig.SystemGxpImpact?.ToString() ?? "Not assessed"
                    ]);
            }
            row++;

            // --- Potential findings ---
            row = WriteSection(ws, row, $"Potential findings ({findings.Count})");
            var findingCols = new[]
            {
                new Col("Unique ID", 1), new Col("Date / Time", 1), new Col("User", 1), new Col("Object", 1),
                new Col("Operation", 1), new Col("Old value", 1), new Col("New value", 1), new Col("Finding", 1),
                new Col("Review status", 1), new Col("Review comment", 1), new Col("Reviewed by", 1), new Col("Reviewed at", 1)
            };
            if (findings.Count == 0)
                row = WriteEmptyNote(ws, row, "No potential findings.");
            else
            {
                row = WriteTableHeader(ws, row, findingCols);
                foreach (var f in findings)
                    row = WriteTableRow(ws, row, findingCols,
                    [
                        f.UniqueIdentifier, await formatDate(f.Timestamp), f.UserID, f.Object, f.Operation,
                        f.OldValue, f.NewValue, f.Finding, ReviewStatusLabel(f.ReviewStatus), f.ReviewComment,
                        f.ReviewedBy, f.ReviewedAt.HasValue ? await formatDate(f.ReviewedAt) : ""
                    ]);
            }
            row++;

            // --- AI analysis (only when it ran) ---
            if (data.ScanResultsAI.Count > 0)
            {
                row = WriteSection(ws, row, "AI analysis");
                var aiCols = new[] { new Col("Insight", 6), new Col("Recommendation", 6) };
                row = WriteTableHeader(ws, row, aiCols);
                foreach (var ai in data.ScanResultsAI)
                    row = WriteTableRow(ws, row, aiCols, [ai.Insight, ai.Recommendation]);
                row++;
            }

            // --- Audit trail of this scan ---
            row = WriteSection(ws, row, $"Audit trail of this scan ({data.AuditTrailEntries.Count})");
            var auditCols = new[]
            {
                new Col("Date / Time (UTC)", 2), new Col("User", 1), new Col("Operation", 1), new Col("Object", 1),
                new Col("Field", 1), new Col("Old value", 2), new Col("New value", 2), new Col("Reason", 2)
            };
            if (data.AuditTrailEntries.Count == 0)
                row = WriteEmptyNote(ws, row, "No audit-trail entries recorded for this scan.");
            else
            {
                row = WriteTableHeader(ws, row, auditCols);
                foreach (var a in data.AuditTrailEntries)
                    row = WriteTableRow(ws, row, auditCols,
                    [
                        a.Timestamp.HasValue ? a.Timestamp.Value.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'") : "",
                        a.UserID, a.Operation, a.Object, a.Field, a.OldValue, a.NewValue, a.Reason
                    ]);
            }
            row++;

            // --- Closing note ---
            var noteText = $"This report is a read-only extract generated from the application. The signed record of " +
                           $"Scan #{scan.Id} is held in the application, which remains the authoritative source.";
            var note = ws.Range(row, 1, row, LastColumn).Merge();
            note.Value = noteText;
            note.Style.Font.Italic = true;
            note.Style.Font.FontColor = XLColor.DimGray;
            FitRowHeight(ws, row, [(noteText, ColumnWidths.Sum())]);
            int lastRow = row;

            // --- Print setup ---
            var ps = ws.PageSetup;
            ps.PaperSize = XLPaperSize.A4Paper;
            ps.PageOrientation = XLPageOrientation.Landscape;
            ps.FitToPages(1, 0);                 // one page wide, as many pages tall as needed
            ps.Margins.Left = ps.Margins.Right = 0.4;
            ps.Margins.Top = 0.5;
            ps.Margins.Bottom = 0.6;
            ps.Margins.Footer = 0.3;
            ps.ShowGridlines = false;
            ps.CenterHorizontally = true;
            ps.PrintAreas.Add(1, 1, lastRow, LastColumn);
            ps.Footer.Left.AddText($"Scan #{scan.Id} review report · generated {generatedAtText} · read-only extract");
            ps.Footer.Right.AddText("Page ");
            ps.Footer.Right.AddText(XLHFPredefinedText.PageNumber);
            ps.Footer.Right.AddText(" of ");
            ps.Footer.Right.AddText(XLHFPredefinedText.NumberOfPages);

            ws.SheetView.View = XLSheetViewOptions.PageLayout;
            ws.SetShowGridLines(false);

            // --- Lock ---
            // Mark every report cell locked explicitly rather than relying on the default style,
            // so sheet protection always covers them.
            ws.Range(1, 1, lastRow, LastColumn).Style.Protection.Locked = true;
            var password = Convert.ToBase64String(RandomNumberGenerator.GetBytes(24));
            ws.Protect(password)
              .AllowNone()
              .AllowElement(XLSheetProtectionElements.SelectLockedCells)
              .AllowElement(XLSheetProtectionElements.SelectUnlockedCells);
            workbook.Protect(password);

            using var stream = new MemoryStream();
            workbook.SaveAs(stream);
            return stream.ToArray();
        }

        public static string ReviewStatusLabel(FindingReviewStatus? status) => status switch
        {
            FindingReviewStatus.FalsePositive         => "False positive",
            FindingReviewStatus.InvestigationRequired => "Investigation required",
            FindingReviewStatus.Deviation             => "Deviation",
            _                                         => "Not reviewed"
        };

        private static int WriteSection(IXLWorksheet ws, int row, string title)
        {
            var range = ws.Range(row, 1, row, LastColumn).Merge();
            range.Value = title;
            range.Style.Font.Bold = true;
            range.Style.Font.FontSize = 11;
            range.Style.Font.FontColor = XLColor.White;
            range.Style.Fill.BackgroundColor = SectionFill;
            range.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            ws.Row(row).Height = 18;
            return row + 1;
        }

        /// <summary>Two label/value pairs on one row: label 2 cols, value 4 cols, twice.</summary>
        private static int WriteKeyValuePair(IXLWorksheet ws, int row, (string Label, string? Value) left, (string Label, string? Value) right)
        {
            var cells = new List<(string?, double)>();
            int col = 1;
            foreach (var (label, value) in new[] { left, right })
            {
                cells.Add(WriteSpan(ws, row, col, 2, label, isLabel: true));
                cells.Add(WriteSpan(ws, row, col + 2, 4, value, isLabel: false));
                col += 6;
            }
            FitRowHeight(ws, row, cells);
            return row + 1;
        }

        private static int WriteKeyValueWide(IXLWorksheet ws, int row, string label, string? value)
        {
            FitRowHeight(ws, row,
            [
                WriteSpan(ws, row, 1, 2, label, isLabel: true),
                WriteSpan(ws, row, 3, LastColumn - 2, value, isLabel: false)
            ]);
            return row + 1;
        }

        private static (string?, double) WriteSpan(IXLWorksheet ws, int row, int col, int span, string? value, bool isLabel)
        {
            var range = ws.Range(row, col, row, col + span - 1);
            if (span > 1) range.Merge();
            range.FirstCell().Value = value ?? string.Empty;
            range.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            range.Style.Border.OutsideBorderColor = XLColor.LightGray;
            if (isLabel)
            {
                range.Style.Font.Bold = true;
                range.Style.Fill.BackgroundColor = LabelFill;
            }
            return (value, SpanWidth(col, span));
        }

        private static int WriteTableHeader(IXLWorksheet ws, int row, IReadOnlyList<Col> cols)
        {
            var cells = new List<(string?, double)>();
            int col = 1;
            foreach (var c in cols)
            {
                var range = ws.Range(row, col, row, col + c.Span - 1);
                if (c.Span > 1) range.Merge();
                range.FirstCell().Value = c.Header;
                range.Style.Font.Bold = true;
                range.Style.Fill.BackgroundColor = HeaderFill;
                range.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                range.Style.Border.OutsideBorderColor = XLColor.Gray;
                cells.Add((c.Header, SpanWidth(col, c.Span)));
                col += c.Span;
            }
            FitRowHeight(ws, row, cells);
            return row + 1;
        }

        private static int WriteTableRow(IXLWorksheet ws, int row, IReadOnlyList<Col> cols, IReadOnlyList<string?> values)
        {
            var cells = new List<(string?, double)>();
            int col = 1;
            for (int i = 0; i < cols.Count; i++)
            {
                var span = cols[i].Span;
                var range = ws.Range(row, col, row, col + span - 1);
                if (span > 1) range.Merge();
                // Set as text so values such as "00123" or "1E5" are shown exactly as recorded.
                range.FirstCell().SetValue(values[i] ?? string.Empty);
                range.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                range.Style.Border.OutsideBorderColor = XLColor.LightGray;
                cells.Add((values[i], SpanWidth(col, span)));
                col += span;
            }
            FitRowHeight(ws, row, cells);
            return row + 1;
        }

        private static int WriteEmptyNote(IXLWorksheet ws, int row, string text)
        {
            var range = ws.Range(row, 1, row, LastColumn).Merge();
            range.Value = text;
            range.Style.Font.Italic = true;
            range.Style.Font.FontColor = XLColor.DimGray;
            return row + 1;
        }

        private static double SpanWidth(int col, int span) =>
            ColumnWidths.Skip(col - 1).Take(span).Sum();

        /// <summary>
        /// Sets the row height from the tallest cell: each text line wraps at roughly the column
        /// width in characters (a 9pt font fits a bit more than the 11pt width unit), and explicit
        /// line breaks start new lines. Capped at Excel's 409pt maximum row height.
        /// </summary>
        private static void FitRowHeight(IXLWorksheet ws, int row, IEnumerable<(string? Text, double Width)> cells)
        {
            int maxLines = 1;
            foreach (var (text, width) in cells)
            {
                if (string.IsNullOrEmpty(text)) continue;
                var charsPerLine = Math.Max(1, (int)(width * 1.15));
                var lines = text.Replace("\r\n", "\n").Split('\n')
                    .Sum(part => Math.Max(1, (int)Math.Ceiling(part.Length / (double)charsPerLine)));
                maxLines = Math.Max(maxLines, lines);
            }
            ws.Row(row).Height = Math.Min(409, maxLines * LineHeight + 3);
        }
    }
}
