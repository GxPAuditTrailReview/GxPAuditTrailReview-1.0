using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Text;
using System.Xml;

namespace AuditTrailReview.Model
{
    public class ScanSignedInfo
    {
        [Key]
        public int Id { get; set; }

        public int ScanID { get; set; }

        public string? UserID { get; set; }

        [Display(Name = "User")]
        public string? UserName { get; set; }

        public DateTime? Timestamp { get; set; }

        public string? Role { get; set; }

        public string? Reason { get; set; }

        /// <summary>
        /// The system's risk class at the moment of this signature (snapshot, so later changes to
        /// the system do not rewrite what applied when the review was signed). NULL = not assessed.
        /// </summary>
        [Display(Name = "Risk class at signing")]
        public SystemRiskClass? SystemRiskClass { get; set; }

        /// <summary>The system's GxP impact at the moment of this signature (snapshot).</summary>
        [Display(Name = "GxP impact at signing")]
        public GxpImpact? SystemGxpImpact { get; set; }

    }
}

