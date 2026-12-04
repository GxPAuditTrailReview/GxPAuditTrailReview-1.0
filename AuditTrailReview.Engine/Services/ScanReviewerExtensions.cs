using AuditTrailReview.Database;
using AuditTrailReview.Model;
using Microsoft.EntityFrameworkCore;

namespace AuditTrailReview.Engine.Services
{
    /// <summary>
    /// Shared "make this user a reviewer of this scan" logic, used by every path that assigns a
    /// user to a scan (manual upload, FTP/API ingestion, Scan list "assign system") and by the
    /// "Add reviewers" popup on Scan/Details. Idempotent: (ScanId, UserId) is unique.
    /// </summary>
    public static class ScanReviewerExtensions
    {
        /// <summary>
        /// Stages a ScanReviewer row for (scanId, userId) unless one already exists (in the
        /// database or already staged on this context). Does NOT call SaveChanges -- the caller
        /// saves, so the reviewer lands in the same save/transaction as its scan. Returns true when
        /// a row was staged.
        /// </summary>
        public static async Task<bool> EnsureScanReviewerAsync(
            this ApplicationDbContext context, int scanId, string? userId, string? addedByUserId = null,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(userId))
                return false;

            var alreadyStaged = context.ScanReviewer.Local.Any(r => r.ScanId == scanId && r.UserId == userId);
            if (alreadyStaged)
                return false;

            var exists = await context.ScanReviewer
                .AnyAsync(r => r.ScanId == scanId && r.UserId == userId, cancellationToken);
            if (exists)
                return false;

            context.ScanReviewer.Add(new ScanReviewerInfo
            {
                ScanId = scanId,
                UserId = userId,
                AddedByUserId = addedByUserId,
                // UTC, see NFR-042.
                AddedOnUtc = DateTime.UtcNow
            });
            return true;
        }
    }
}
