IF COL_LENGTH(N'dbo.Messages', N'RenderPayloadJson') IS NULL
BEGIN
	ALTER TABLE dbo.Messages
	ADD RenderPayloadJson NVARCHAR(MAX) NULL;
END;
