-- FC-04: risk class per system.
-- Adds RiskClass (1=Low, 2=Medium, 3=High) and GxpImpact (0=None, 1=Indirect, 2=Direct) to dbo.SystemATR,
-- both NULLable: NULL means "not assessed" (existing systems stay unassessed on purpose).
-- Adds SystemRiskClass / SystemGxpImpact to dbo.ScanSigned: a snapshot of the system's values at
-- the moment a review is signed/reopened, so later edits to the system do not change the record.
-- Informational only -- nothing in the engine reads these columns yet.
-- Safe to run more than once -- every step checks before it acts.

USE [GxPAuditTrail]
GO

IF COL_LENGTH('dbo.SystemATR', 'RiskClass') IS NULL
    ALTER TABLE [dbo].[SystemATR] ADD [RiskClass] [int] NULL
GO

IF COL_LENGTH('dbo.SystemATR', 'GxpImpact') IS NULL
    ALTER TABLE [dbo].[SystemATR] ADD [GxpImpact] [int] NULL
GO

IF COL_LENGTH('dbo.ScanSigned', 'SystemRiskClass') IS NULL
    ALTER TABLE [dbo].[ScanSigned] ADD [SystemRiskClass] [int] NULL
GO

IF COL_LENGTH('dbo.ScanSigned', 'SystemGxpImpact') IS NULL
    ALTER TABLE [dbo].[ScanSigned] ADD [SystemGxpImpact] [int] NULL
GO
