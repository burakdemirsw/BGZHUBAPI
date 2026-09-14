IF EXISTS
(
	SELECT 1
	FROM sys.key_constraints
	WHERE [type] = 'UQ'
	  AND [name] = N'UQ_AiAssistants_CompanyId'
	  AND [parent_object_id] = OBJECT_ID(N'dbo.AiAssistants')
)
BEGIN
	ALTER TABLE dbo.AiAssistants
	DROP CONSTRAINT UQ_AiAssistants_CompanyId;
END;

IF EXISTS
(
	SELECT 1
	FROM sys.indexes
	WHERE [name] = N'UQ_AiAssistants_CompanyId'
	  AND [object_id] = OBJECT_ID(N'dbo.AiAssistants')
)
BEGIN
	DROP INDEX UQ_AiAssistants_CompanyId ON dbo.AiAssistants;
END;

IF NOT EXISTS
(
	SELECT 1
	FROM sys.indexes
	WHERE [name] = N'idx_AiAssistants_CompanyId'
	  AND [object_id] = OBJECT_ID(N'dbo.AiAssistants')
)
BEGIN
	CREATE INDEX idx_AiAssistants_CompanyId
		ON dbo.AiAssistants(CompanyId);
END;