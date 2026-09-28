IF COL_LENGTH(N'dbo.AiAssistants', N'[Order]') IS NULL
BEGIN
	ALTER TABLE dbo.AiAssistants
	ADD [Order] INT NOT NULL CONSTRAINT DF_AiAssistants_Order DEFAULT (0);
END;