namespace AuditTrailReview.Model
{
    /// <summary>
    /// Risk class of a system, set by its owners from their own risk assessment (FC-04). Stored as an
    /// int in <see cref="SystemATRInfo.RiskClass"/>; NULL means "not assessed" (deliberately no
    /// default, so an unassessed system is never mistaken for an assessed "Medium"). Informational
    /// only in v1.0: it does not change rules, review frequency or reviewers.
    /// </summary>
    public enum SystemRiskClass
    {
        Low = 1,
        Medium = 2,
        High = 3
    }

    /// <summary>
    /// GxP impact of the data a system holds, stored in <see cref="SystemATRInfo.GxpImpact"/>
    /// (NULL = not assessed).
    /// </summary>
    public enum GxpImpact
    {
        None = 0,
        Indirect = 1,
        Direct = 2
    }
}
