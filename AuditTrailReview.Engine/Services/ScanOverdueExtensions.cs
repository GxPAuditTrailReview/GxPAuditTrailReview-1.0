using AuditTrailReview.Model;

namespace AuditTrailReview.Engine.Services
{
    /// <summary>
    /// The one definition of an "overdue review", shared by the Dashboard's "Overdue reviews"
    /// card (the count) and the Scans list's overdue filter (the rows behind that count), so the
    /// two can never disagree.
    /// </summary>
    public static class ScanOverdueExtensions
    {
        /// <summary>
        /// Open scans whose Review period end (<see cref="ScanInfo.ReviewPeriodEndUtc"/>, stored as
        /// the end of that day in UTC) is before <paramref name="nowUtc"/>. Closed scans and scans
        /// with no recorded end date (created before that column existed) are never overdue.
        /// </summary>
        public static IQueryable<ScanInfo> WhereOverdue(this IQueryable<ScanInfo> scans, DateTime nowUtc) =>
            scans.Where(s => !s.ScanClosed && s.ReviewPeriodEndUtc != null && s.ReviewPeriodEndUtc < nowUtc);
    }
}
