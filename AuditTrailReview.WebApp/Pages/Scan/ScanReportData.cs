using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AuditTrailReview.Database;
using AuditTrailReview.Model;
using Microsoft.EntityFrameworkCore;

namespace AuditTrailReview.WebApp.Pages.Scan
{
    /// <summary>
    /// Everything the two Scan/Details downloads need ("Export to Excel" and "Review report"),
    /// loaded once by <see cref="LoadAsync"/>. Both handlers use this one loader so the raw
    /// workbook and the printable report can never disagree about which rows count as potential
    /// findings, or in which order the signatures and audit-trail entries are listed.
    /// </summary>
    public sealed class ScanReportData
    {
        public required ScanInfo Scan { get; init; }
        public required List<ScanResultInfo> ScanResults { get; init; }

        /// <summary>Same filter as the Potential findings tab: a non-empty Finding, or a user ID
        /// shorter than EngineSettings.UsernameMinLength.</summary>
        public required List<ScanResultInfo> PotentialFindings { get; init; }
        public required List<ScanResultAIInfo> ScanResultsAI { get; init; }

        /// <summary>Oldest first.</summary>
        public required List<ScanSignedInfo> Signatures { get; init; }

        /// <summary>Newest first (same as the Audit trail tab).</summary>
        public required List<AuditTrailInfo> AuditTrailEntries { get; init; }

        /// <summary>Returns null when no scan has this id.</summary>
        public static async Task<ScanReportData?> LoadAsync(ApplicationDbContext context, int id, CancellationToken ct = default)
        {
            var scan = await context.Scan.FirstOrDefaultAsync(m => m.Id == id, ct);
            if (scan == null)
                return null;

            if (scan.SystemID != 0)
                scan.System = await context.SystemATR.FirstOrDefaultAsync(sys => sys.Id == scan.SystemID, ct);

            var scanResults = await context.ScanResult
                .Where(sr => sr.ScanID == id)
                .ToListAsync(ct);

            var scanResultsAI = await context.ScanResultAI
                .Where(ai => ai.ScanID == id)
                .ToListAsync(ct);

            var settings = await context.EngineSettings.FirstOrDefaultAsync(ct) ?? new EngineSettings();
            var potentialFindings = scanResults
                .Where(sr => (sr.Finding != null && sr.Finding.Trim().Length != 0)
                          || (sr.UserID != null && sr.UserID.Length < settings.UsernameMinLength))
                .ToList();

            var signatures = await context.ScanSigned
                .Where(s => s.ScanID == id)
                .OrderBy(s => s.Timestamp)
                .ToListAsync(ct);

            var auditTrailEntries = await context.AuditTrail
                .Where(a => a.ScanID == id)
                .OrderByDescending(a => a.Timestamp)
                .ToListAsync(ct);

            return new ScanReportData
            {
                Scan              = scan,
                ScanResults       = scanResults,
                PotentialFindings = potentialFindings,
                ScanResultsAI     = scanResultsAI,
                Signatures        = signatures,
                AuditTrailEntries = auditTrailEntries
            };
        }
    }
}
