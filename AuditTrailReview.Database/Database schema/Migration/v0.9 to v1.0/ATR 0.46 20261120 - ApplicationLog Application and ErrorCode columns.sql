-- ApplicationLog: error codes for Warning-and-above log events.
-- 1. Adds [Application] nvarchar(128) NULL if it is missing. All three components (WebApp,
--    IntegrationHub.API, IntegrationHub.WorkerService) write this column through the Serilog
--    MSSqlServer sink, and AuditTrailReview.Model.ApplicationLog maps it, but the ATR 0.9
--    snapshot creates the table without it -- on such a database every log write fails.
-- 2. Adds [ErrorCode] nvarchar(16) NULL: the stable code (e.g. 'ATR-4002') every Warning,
--    Error and Fatal event now carries. Catalogue: AuditTrailReview.Docs/Tech/Error Codes.md;
--    source: AuditTrailReview.Engine/Logging/ErrorCodes.cs.
-- 3. Adds index IX_ApplicationLog_ErrorCode so support can filter the log by code.
-- Safe to run more than once -- every step checks before it acts.

USE [GxPAuditTrail]
GO

IF OBJECT_ID('dbo.ApplicationLog') IS NOT NULL
   AND COL_LENGTH('dbo.ApplicationLog', 'Application') IS NULL
    ALTER TABLE [dbo].[ApplicationLog] ADD [Application] [nvarchar](128) NULL
GO

IF OBJECT_ID('dbo.ApplicationLog') IS NOT NULL
   AND COL_LENGTH('dbo.ApplicationLog', 'ErrorCode') IS NULL
    ALTER TABLE [dbo].[ApplicationLog] ADD [ErrorCode] [nvarchar](16) NULL
GO

IF OBJECT_ID('dbo.ApplicationLog') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.indexes
                   WHERE name = 'IX_ApplicationLog_ErrorCode'
                     AND object_id = OBJECT_ID('dbo.ApplicationLog'))
    CREATE NONCLUSTERED INDEX [IX_ApplicationLog_ErrorCode] ON [dbo].[ApplicationLog] ([ErrorCode] ASC)
GO
