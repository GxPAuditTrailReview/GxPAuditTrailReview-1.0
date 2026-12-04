namespace AuditTrailReview.ConsoleApp
{
    /// <summary>
    /// Stable error codes (8xxx range) for every Warning-or-above event the Console client logs.
    /// The Console client has no reference to AuditTrailReview.Engine, so it keeps its own list
    /// rather than sharing AuditTrailReview.Engine.Logging.ErrorCodes; the codes, ranges and
    /// "never reuse a code" rule are the same, and the full catalogue for both is
    /// AuditTrailReview.Docs/Tech/Error Codes.md. Logged as <c>"[{ErrorCode:l}] ..."</c>, so
    /// the code starts every line in the console and in Logs/console-*.log.
    /// </summary>
    internal static class ConsoleErrorCodes
    {
        public const string ConsoleTerminated = "ATR-8001";
        public const string ConfigFileMissingTemplateCreated = "ATR-8002";
        public const string ConfigTemplateCreateFailed = "ATR-8003";
        public const string ConfigFileUnreadable = "ATR-8004";
        public const string ScanFileNotFound = "ATR-8005";
        public const string ApiBaseUrlMissing = "ATR-8006";
        public const string ApiKeyMissing = "ATR-8007";
        public const string ScanRequestRejected = "ATR-8008";
        public const string ScanRequestFailed = "ATR-8009";
        public const string JobIdUnreadable = "ATR-8010";
        public const string JobStatusCheckFailed = "ATR-8011";
        public const string ScanJobFailed = "ATR-8012";
        public const string ScanWaitTimedOut = "ATR-8013";
    }
}
