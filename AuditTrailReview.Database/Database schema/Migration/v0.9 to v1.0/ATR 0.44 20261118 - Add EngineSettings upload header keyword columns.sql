-- Upload header mapping: admin-extendable keywords per audit trail attribute.
-- Adds 11 NULLable nvarchar(max) columns to dbo.EngineSettings (comma/newline separated lists that extend
-- AuditTrailMapper's built-in header keywords): UserIdKeywords, OperationKeywords, DateTimeKeywords,
-- UniqueIdentifierKeywords, OldValueKeywords, NewValueKeywords, ReasonKeywords, ObjectTypeKeywords,
-- FieldKeywords, SourceKeywords, ObjectKeywords. NULL = nothing added, so existing behaviour is unchanged.
-- Safe to run more than once -- every step checks before it acts.

USE [GxPAuditTrail]
GO

IF COL_LENGTH('dbo.EngineSettings', 'UserIdKeywords') IS NULL
    ALTER TABLE [dbo].[EngineSettings] ADD [UserIdKeywords] [nvarchar](max) NULL
GO

IF COL_LENGTH('dbo.EngineSettings', 'OperationKeywords') IS NULL
    ALTER TABLE [dbo].[EngineSettings] ADD [OperationKeywords] [nvarchar](max) NULL
GO

IF COL_LENGTH('dbo.EngineSettings', 'DateTimeKeywords') IS NULL
    ALTER TABLE [dbo].[EngineSettings] ADD [DateTimeKeywords] [nvarchar](max) NULL
GO

IF COL_LENGTH('dbo.EngineSettings', 'UniqueIdentifierKeywords') IS NULL
    ALTER TABLE [dbo].[EngineSettings] ADD [UniqueIdentifierKeywords] [nvarchar](max) NULL
GO

IF COL_LENGTH('dbo.EngineSettings', 'OldValueKeywords') IS NULL
    ALTER TABLE [dbo].[EngineSettings] ADD [OldValueKeywords] [nvarchar](max) NULL
GO

IF COL_LENGTH('dbo.EngineSettings', 'NewValueKeywords') IS NULL
    ALTER TABLE [dbo].[EngineSettings] ADD [NewValueKeywords] [nvarchar](max) NULL
GO

IF COL_LENGTH('dbo.EngineSettings', 'ReasonKeywords') IS NULL
    ALTER TABLE [dbo].[EngineSettings] ADD [ReasonKeywords] [nvarchar](max) NULL
GO

IF COL_LENGTH('dbo.EngineSettings', 'ObjectTypeKeywords') IS NULL
    ALTER TABLE [dbo].[EngineSettings] ADD [ObjectTypeKeywords] [nvarchar](max) NULL
GO

IF COL_LENGTH('dbo.EngineSettings', 'FieldKeywords') IS NULL
    ALTER TABLE [dbo].[EngineSettings] ADD [FieldKeywords] [nvarchar](max) NULL
GO

IF COL_LENGTH('dbo.EngineSettings', 'SourceKeywords') IS NULL
    ALTER TABLE [dbo].[EngineSettings] ADD [SourceKeywords] [nvarchar](max) NULL
GO

IF COL_LENGTH('dbo.EngineSettings', 'ObjectKeywords') IS NULL
    ALTER TABLE [dbo].[EngineSettings] ADD [ObjectKeywords] [nvarchar](max) NULL
GO
