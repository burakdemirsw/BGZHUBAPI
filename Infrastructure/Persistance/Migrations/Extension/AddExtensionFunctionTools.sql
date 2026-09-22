IF OBJECT_ID(N'dbo.ExtensionFunctionTools', N'U') IS NULL
BEGIN
	CREATE TABLE dbo.ExtensionFunctionTools
	(
		Id UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
		ExtensionId UNIQUEIDENTIFIER NOT NULL,
		CompanyId UNIQUEIDENTIFIER NULL,
		ToolName NVARCHAR(100) NOT NULL,
		ToolDescription NVARCHAR(1000) NOT NULL,
		ParametersJson NVARCHAR(MAX) NULL,
		SchemaJson NVARCHAR(MAX) NULL,
		ExamplePrompt NVARCHAR(500) NULL,
		IsActive BIT NOT NULL CONSTRAINT DF_ExtensionFunctionTools_IsActive DEFAULT (1),
		TimeoutSeconds INT NOT NULL CONSTRAINT DF_ExtensionFunctionTools_TimeoutSeconds DEFAULT (30),
		SortOrder INT NOT NULL CONSTRAINT DF_ExtensionFunctionTools_SortOrder DEFAULT (0),
		CreatedDate DATETIME2 NOT NULL,
		UpdatedDate DATETIME2 NOT NULL,
		CONSTRAINT FK_ExtensionFunctionTools_ExtensionDefinitions
			FOREIGN KEY (ExtensionId) REFERENCES dbo.ExtensionDefinitions(Id) ON DELETE CASCADE,
		CONSTRAINT FK_ExtensionFunctionTools_Companies
			FOREIGN KEY (CompanyId) REFERENCES dbo.Companies(Id) ON DELETE NO ACTION
	);

	-- CompanyId NULL olan (global) tanımlar aynı extension içinde tekil ToolName taşır.
	CREATE UNIQUE INDEX UX_ExtensionFunctionTools_ExtensionId_ToolName_CompanyId
		ON dbo.ExtensionFunctionTools(ExtensionId, ToolName, CompanyId);

	CREATE INDEX IX_ExtensionFunctionTools_ExtensionId_IsActive_SortOrder
		ON dbo.ExtensionFunctionTools(ExtensionId, IsActive, SortOrder);

	CREATE INDEX IX_ExtensionFunctionTools_CompanyId
		ON dbo.ExtensionFunctionTools(CompanyId);
END;
