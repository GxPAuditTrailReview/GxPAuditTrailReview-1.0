namespace AuditTrailReview.Engine.Logging
{
    /// <summary>
    /// Stable error codes for every Warning-or-above log event written by the WebApp,
    /// IntegrationHub.API and IntegrationHub.WorkerService. The full catalogue -- meaning, likely
    /// cause and what to do -- is AuditTrailReview.Docs/Tech/Error Codes.md; keep the two in step.
    ///
    /// How a code is logged: every Warning/Error/Critical call starts its message template with
    /// <c>"[{ErrorCode:l}] "</c> and passes one of these constants as the first argument, e.g.
    /// <code>_logger.LogError(ex, "[{ErrorCode:l}] Failed to process file '{FileName}'", ErrorCodes.FtpFileProcessingFailed, file);</code>
    /// That way the code is (a) visible at the start of the rendered message on the console and
    /// in dbo.ApplicationLog.Message, and (b) captured by Serilog as a plain "ErrorCode" property,
    /// which the MSSqlServer sink writes to its own dbo.ApplicationLog.ErrorCode column (see each
    /// component's appsettings.json additionalColumns and ATR 0.46). The ":l" format stops
    /// Serilog from rendering the string in quotes.
    ///
    /// Where a user sees an error message caused by a logged event, the message ends with the
    /// same code in brackets (e.g. "... (ATR-7001)") so support can find the matching log row.
    ///
    /// Rules: a code is never reused or renumbered once released -- retire it in the document
    /// instead. Ranges: 1xxx host startup and configuration, 2xxx security and sign-in,
    /// 3xxx scan processing and rules, 4xxx upload job queue and background tasks, 5xxx FTP
    /// ingestion, 6xxx AI analysis, 7xxx email. 8xxx is the Console client, which has no Engine
    /// reference and keeps its own copy in AuditTrailReview.Console/ConsoleErrorCodes.cs.
    /// </summary>
    public static class ErrorCodes
    {
        // 1xxx -- host startup and configuration
        public const string WebAppStartupFailed = "ATR-1001";
        public const string ApiStartupFailed = "ATR-1002";
        public const string WorkerServiceStartupFailed = "ATR-1003";
        public const string SecuritySettingsUnreadable = "ATR-1004";
        public const string SeedAccountNotConfigured = "ATR-1005";
        public const string SeedAccountCreationFailed = "ATR-1006";
        public const string DisplayTimeZoneInvalid = "ATR-1007";
        public const string WebAppUnhandledError = "ATR-1008";
        public const string ApiUnhandledError = "ATR-1009";

        // 2xxx -- security and sign-in
        public const string AccountLockedOut = "ATR-2001";
        public const string InvalidAuthenticatorCode = "ATR-2002";
        public const string InvalidRecoveryCode = "ATR-2003";
        public const string EncryptionKeyMisconfigured = "ATR-2004";
        public const string StoredApiKeyDecryptFailed = "ATR-2005";
        public const string ApiRateLimitExceeded = "ATR-2006";

        // 3xxx -- scan processing and rules
        public const string ScanSystemNotFound = "ATR-3001";
        public const string ScanUnsupportedFileType = "ATR-3002";
        public const string WorkdayTimeZoneInvalid = "ATR-3003";
        public const string ApiUploadDatabaseUnavailable = "ATR-3004";

        // 4xxx -- upload job queue and background tasks
        public const string UploadJobFailedRequeued = "ATR-4001";
        public const string UploadJobFailedPermanently = "ATR-4002";
        public const string UploadJobsRecoveredAtStartup = "ATR-4003";
        public const string UploadJobsFailedByRestart = "ATR-4004";
        public const string BackgroundWorkItemFailed = "ATR-4005";
        public const string UploadJobRecoveryFailed = "ATR-4006";
        public const string UploadJobPollingFailed = "ATR-4007";

        // 5xxx -- FTP ingestion
        public const string FtpClaimRecoveryFailed = "ATR-5001";
        public const string FtpCheckFailed = "ATR-5002";
        public const string FtpFilesRecoveredAtStartup = "ATR-5003";
        public const string FtpNotConfigured = "ATR-5004";
        public const string FtpFileProcessingFailed = "ATR-5005";
        public const string FtpFileRetriesExhausted = "ATR-5006";
        public const string FtpFileMoveSourceMissing = "ATR-5007";
        public const string FtpFileMoveFailed = "ATR-5008";
        public const string FtpFileMovePermissionHint = "ATR-5009";
        public const string FtpStaleFilesRetried = "ATR-5010";
        public const string FtpConnectionTestFailed = "ATR-5011";

        // 6xxx -- AI analysis
        public const string AiAnalysisTimedOut = "ATR-6001";
        public const string AiAnalysisFailed = "ATR-6002";
        public const string AiResponseUnparseable = "ATR-6003";

        // 7xxx -- email
        public const string CredentialsEmailFailedOnCreate = "ATR-7001";
        public const string CredentialsEmailResendFailed = "ATR-7002";
        public const string TestEmailFailed = "ATR-7003";
    }
}
