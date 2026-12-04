-- FC-01: review period and review conclusion per scan.
-- Adds dbo.Scan.ReviewPeriodEndUtc (NULLable): the end of the period this review covers. New scans get
-- ScanDate + GeneralSettings.ReviewPeriodDays; the reviewer may change it (with a reason, audited) until
-- the review is closed. NULL on existing scans = not recorded (deliberately not back-filled).
-- Adds dbo.Scan.ReviewConclusion (NULLable): the reviewer's mandatory conclusion, entered when the review
-- is closed and approved. NULL while the review is open.
-- Adds dbo.GeneralSettings.ReviewPeriodDays (default 7): the period added to the upload date.
-- Safe to run more than once -- every step checks before it acts.

USE [GxPAuditTrail]
GO

IF COL_LENGTH('dbo.Scan', 'ReviewPeriodEndUtc') IS NULL
    ALTER TABLE [dbo].[Scan] ADD [ReviewPeriodEndUtc] [datetime2](7) NULL
GO

IF COL_LENGTH('dbo.Scan', 'ReviewConclusion') IS NULL
    ALTER TABLE [dbo].[Scan] ADD [ReviewConclusion] [nvarchar](max) NULL
GO

IF COL_LENGTH('dbo.GeneralSettings', 'ReviewPeriodDays') IS NULL
    ALTER TABLE [dbo].[GeneralSettings] ADD [ReviewPeriodDays] [int] NOT NULL
        CONSTRAINT [DF_GeneralSettings_ReviewPeriodDays] DEFAULT (7)
GO
