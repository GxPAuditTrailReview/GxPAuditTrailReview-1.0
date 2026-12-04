using System;
using System.ComponentModel.DataAnnotations;

namespace AuditTrailReview.Model
{
    /// <summary>
    /// A user who is expected to review a Scan. A Scan can have many reviewers. The user assigned
    /// to the scan (ScanInfo.UserId) is added automatically as the default reviewer (see
    /// AuditTrailReview.Engine.ScanReviewerService); more can be added from the "Add reviewers"
    /// popup on Pages/Scan/Details.cshtml. Drives the "Scans to review" tab of the Dashboard.
    ///
    /// ScanId and UserId reference Scan.Id and AspNetUsers.Id by convention only -- this codebase
    /// does not add DB-level FOREIGN KEY constraints for Scan's child tables, and a deleted user
    /// must never block anything. (Users who are reviewers are still protected from deletion by
    /// UserScanActivityService.) Unique on (ScanId, UserId).
    /// </summary>
    public class ScanReviewerInfo
    {
        [Key]
        public int Id { get; set; }

        public int ScanId { get; set; }

        [Required]
        [MaxLength(450)]
        public string UserId { get; set; } = string.Empty;

        /// <summary>AspNetUsers.Id of whoever added this reviewer; null for the automatic default.</summary>
        [MaxLength(450)]
        public string? AddedByUserId { get; set; }

        /// <summary>UTC (NFR-042).</summary>
        public DateTime AddedOnUtc { get; set; }
    }
}
