using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using AuditTrailReview.Database;
using AuditTrailReview.Model;
using AuditTrailReview.Engine.Services;

namespace AuditTrailReview.WebApp.Pages.Dashboard
{
    [Authorize]
    public class IndexModel : PageModel
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public IndexModel(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        public List<ScanInfo> LatestScans { get; set; } = new();
        /// <summary>Open (not closed) scans where the current user is a reviewer -- "Scans to review" tab.</summary>
        public List<ScanInfo> MyScansToReview { get; set; } = new();

        /// <summary>Rows per page of the "My scans to review / approval" tab.</summary>
        public const int ToReviewPageSize = 5;

        /// <summary>Requested page (1-based) of the "My scans to review / approval" tab; clamped in OnGetAsync.</summary>
        [BindProperty(SupportsGet = true)]
        public int ToReviewPage { get; set; } = 1;

        /// <summary>Which scan tab is shown: "latest" (default) or "toreview" (set by the pager links).</summary>
        [BindProperty(SupportsGet = true)]
        public string? Tab { get; set; }

        /// <summary>All open scans the user is a reviewer of (not just the current page).</summary>
        public int MyScansToReviewTotal { get; set; }
        public int ToReviewTotalPages => Math.Max(1, (int)Math.Ceiling(MyScansToReviewTotal / (double)ToReviewPageSize));
        public int TotalScans { get; set; }
        public int ScansToReview { get; set; }
        public int TotalSystems { get; set; }
        /// <summary>Open scans whose Review period end has passed -- the "Overdue reviews" card.</summary>
        public int OverdueReviews { get; set; }

        /// <summary>
        /// Fills each scan's System via one small lookup instead of Include(s => s.System).
        /// ScanInfo.SystemID is a non-nullable int (0 = "no system assigned"), so EF treats the
        /// relationship as required and Include silently drops scans with no system assigned --
        /// they would vanish from both dashboard tabs. Same approach as Scan/Index.cshtml.cs.
        /// </summary>
        private async Task AttachSystemsAsync(IReadOnlyCollection<ScanInfo> scans)
        {
            var systemIds = scans.Select(s => s.SystemID).Where(id => id != 0).Distinct().ToList();
            if (systemIds.Count == 0)
                return;

            var systemsById = await _context.SystemATR
                .Where(sys => systemIds.Contains(sys.Id))
                .ToDictionaryAsync(sys => sys.Id);

            foreach (var scan in scans)
                if (scan.SystemID != 0 && systemsById.TryGetValue(scan.SystemID, out var system))
                    scan.System = system;
        }

        public async Task OnGetAsync()
        {
            // Get my latest 5 scans with system information
            var userId = _userManager.GetUserId(User);
            LatestScans = await _context.Scan
                .Where(s => s.UserId == userId)
                .OrderByDescending(s => s.ScanDate)
                .Take(5)
                .ToListAsync();

            // Open scans I am a reviewer of (default reviewer = the user assigned to the scan).
            // Paged ToReviewPageSize at a time; the tab badge shows the full total.
            if (userId is not null)
            {
                var toReview = _context.Scan
                    .Where(s => !s.ScanClosed &&
                                _context.ScanReviewer.Any(r => r.ScanId == s.Id && r.UserId == userId));
                MyScansToReviewTotal = await toReview.CountAsync();
                ToReviewPage = Math.Clamp(ToReviewPage, 1, ToReviewTotalPages);

                MyScansToReview = await toReview
                    .OrderByDescending(s => s.ScanDate)
                    .ThenByDescending(s => s.Id)
                    .Skip((ToReviewPage - 1) * ToReviewPageSize)
                    .Take(ToReviewPageSize)
                    .ToListAsync();
            }

            await AttachSystemsAsync(LatestScans.Concat(MyScansToReview).ToList());

            // Get dashboard statistics
            TotalScans = await _context.Scan.CountAsync();
            ScansToReview = await _context.Scan.CountAsync(s => !s.ScanClosed);
            TotalSystems = await _context.SystemATR.CountAsync();

            // Overdue reviews: open scans whose Review period end (ScanInfo.ReviewPeriodEndUtc,
            // stored as the end of that day in UTC) has already passed. Scans without a recorded
            // end date (created before that column existed) are never counted as overdue.
            // Same predicate as the Scans list's overdue filter (the card links there).
            OverdueReviews = await _context.Scan.WhereOverdue(DateTime.UtcNow).CountAsync();
        }
    }
}
