-- Adds dbo.ScanReviewer: the users expected to review a scan (many per scan). Written by the
-- "Add reviewers" popup on Scan/Details and automatically for the user assigned to the scan
-- (Scan.UserId); read by the Dashboard "Scans to review" tab.
-- ScanId / UserId reference Scan.Id / AspNetUsers.Id by convention only (deliberately NOT foreign
-- keys, same as the other Scan child tables, so deleting a user never blocks).
-- Existing scans that have a Scan.UserId get that user as their default reviewer (back-fill).
-- Safe to run more than once -- every step checks before it acts.

USE [GxPAuditTrail]
GO

IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'ScanReviewer')
BEGIN
    CREATE TABLE [dbo].[ScanReviewer](
        [Id] [int] IDENTITY(1,1) NOT NULL,
        [ScanId] [int] NOT NULL,
        [UserId] [nvarchar](450) NOT NULL,
        [AddedByUserId] [nvarchar](450) NULL,
        [AddedOnUtc] [datetime2](7) NOT NULL,
     CONSTRAINT [PK_ScanReviewer] PRIMARY KEY CLUSTERED
    (
        [Id] ASC
    ) ON [PRIMARY]
    ) ON [PRIMARY]
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_ScanReviewer_ScanId_UserId' AND object_id = OBJECT_ID('dbo.ScanReviewer'))
    CREATE UNIQUE NONCLUSTERED INDEX [IX_ScanReviewer_ScanId_UserId] ON [dbo].[ScanReviewer] ([ScanId] ASC, [UserId] ASC)
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_ScanReviewer_UserId' AND object_id = OBJECT_ID('dbo.ScanReviewer'))
    CREATE NONCLUSTERED INDEX [IX_ScanReviewer_UserId] ON [dbo].[ScanReviewer] ([UserId] ASC)
GO

-- Back-fill: the user already assigned to each scan becomes its default reviewer.
INSERT INTO [dbo].[ScanReviewer] ([ScanId], [UserId], [AddedByUserId], [AddedOnUtc])
SELECT s.[Id], s.[UserId], NULL, SYSUTCDATETIME()
FROM [dbo].[Scan] s
WHERE s.[UserId] IS NOT NULL
  AND NOT EXISTS (SELECT 1 FROM [dbo].[ScanReviewer] r WHERE r.[ScanId] = s.[Id] AND r.[UserId] = s.[UserId])
GO
