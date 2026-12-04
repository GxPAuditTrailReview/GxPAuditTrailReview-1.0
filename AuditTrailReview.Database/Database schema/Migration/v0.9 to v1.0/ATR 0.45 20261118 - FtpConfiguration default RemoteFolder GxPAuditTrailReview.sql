-- FTP: the default remote folder is now '/GxPAuditTrailReview' instead of the server root '/'
-- (matches FtpConfiguration.DefaultRemoteFolder in AuditTrailReview.Model).
-- 1. Replaces the DF_FtpConfiguration_RemoteFolder default constraint.
-- 2. Updates the seeded row only while FTP has never been configured (Host empty and RemoteFolder
--    still '/'), so a folder an admin chose on purpose is never changed.
-- Safe to run more than once -- every step checks before it acts.

USE [GxPAuditTrail]
GO

IF EXISTS (SELECT 1 FROM sys.default_constraints
           WHERE name = 'DF_FtpConfiguration_RemoteFolder'
             AND parent_object_id = OBJECT_ID('dbo.FtpConfiguration')
             AND definition <> '(''/GxPAuditTrailReview'')'
             AND definition <> '(N''/GxPAuditTrailReview'')')
    ALTER TABLE [dbo].[FtpConfiguration] DROP CONSTRAINT [DF_FtpConfiguration_RemoteFolder]
GO

IF OBJECT_ID('dbo.FtpConfiguration') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.default_constraints
                   WHERE name = 'DF_FtpConfiguration_RemoteFolder'
                     AND parent_object_id = OBJECT_ID('dbo.FtpConfiguration'))
    ALTER TABLE [dbo].[FtpConfiguration] ADD CONSTRAINT [DF_FtpConfiguration_RemoteFolder] DEFAULT (N'/GxPAuditTrailReview') FOR [RemoteFolder]
GO

IF OBJECT_ID('dbo.FtpConfiguration') IS NOT NULL
    UPDATE [dbo].[FtpConfiguration]
       SET [RemoteFolder] = N'/GxPAuditTrailReview'
     WHERE [RemoteFolder] = N'/'
       AND ([Host] IS NULL OR LTRIM(RTRIM([Host])) = N'')
GO
