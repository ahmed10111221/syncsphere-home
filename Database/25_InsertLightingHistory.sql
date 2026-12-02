USE [$(LightingDatabase)];
GO

-- Preserve existing samples. Setup does not generate synthetic history.
-- LightingRepository records history when it commits an actual device change.
SELECT COUNT_BIG(*) AS ExistingHistoryRows FROM dbo.LightingHistory;
GO
