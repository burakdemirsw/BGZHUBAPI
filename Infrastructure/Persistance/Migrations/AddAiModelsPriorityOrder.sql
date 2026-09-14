IF COL_LENGTH(N'dbo.AiModels', N'PriorityOrder') IS NULL
BEGIN
	ALTER TABLE dbo.AiModels
	ADD PriorityOrder INT NOT NULL CONSTRAINT DF_AiModels_PriorityOrder DEFAULT (0);
END;

IF NOT EXISTS
(
	SELECT 1
	FROM sys.indexes
	WHERE name = N'IX_AiModels_AiProviderId_PriorityOrder'
	  AND object_id = OBJECT_ID(N'dbo.AiModels')
)
BEGIN
	CREATE INDEX IX_AiModels_AiProviderId_PriorityOrder
		ON dbo.AiModels(AiProviderId, PriorityOrder);
END;