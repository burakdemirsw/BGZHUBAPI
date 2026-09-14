IF OBJECT_ID(N'dbo.ExtensionDefinitions', N'U') IS NOT NULL
	AND COL_LENGTH(N'dbo.ExtensionDefinitions', N'Mention') IS NULL
BEGIN
	ALTER TABLE dbo.ExtensionDefinitions
	ADD Mention NVARCHAR(500) NULL;
END;