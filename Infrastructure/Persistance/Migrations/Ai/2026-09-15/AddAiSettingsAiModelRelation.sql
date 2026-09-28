IF COL_LENGTH(N'dbo.AiSettings', N'AiModelId') IS NULL
BEGIN
	ALTER TABLE dbo.AiSettings
	ADD AiModelId UNIQUEIDENTIFIER NULL;
END;

IF NOT EXISTS
(
	SELECT 1
	FROM sys.indexes
	WHERE name = N'IX_AiSettings_AiModelId'
	  AND object_id = OBJECT_ID(N'dbo.AiSettings')
)
BEGIN
	CREATE INDEX IX_AiSettings_AiModelId
		ON dbo.AiSettings(AiModelId);
END;

IF NOT EXISTS
(
	SELECT 1
	FROM sys.foreign_keys
	WHERE name = N'FK_AiSettings_AiModels_AiModelId'
)
BEGIN
	ALTER TABLE dbo.AiSettings
	ADD CONSTRAINT FK_AiSettings_AiModels_AiModelId
		FOREIGN KEY (AiModelId)
		REFERENCES dbo.AiModels(Id)
		ON DELETE SET NULL;
END;
