IF OBJECT_ID(N'dbo.NebimSchemaObjects', N'U') IS NULL
BEGIN
	CREATE TABLE dbo.NebimSchemaObjects
	(
		Id UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
		CompanyId UNIQUEIDENTIFIER NOT NULL,
		SchemaName NVARCHAR(128) NOT NULL,
		ObjectName NVARCHAR(256) NOT NULL,
		ObjectType NVARCHAR(60) NOT NULL,
		ProcedureCount INT NOT NULL CONSTRAINT DF_NebimSchemaObjects_ProcedureCount DEFAULT (0),
		[Domain] NVARCHAR(100) NULL,
		BusinessName NVARCHAR(256) NULL,
		[Description] NVARCHAR(1000) NULL,
		Priority INT NOT NULL CONSTRAINT DF_NebimSchemaObjects_Priority DEFAULT (0),
		IsAllowed BIT NOT NULL CONSTRAINT DF_NebimSchemaObjects_IsAllowed DEFAULT (1),
		LastSyncedAt DATETIME2 NOT NULL,
		CreatedDate DATETIME2 NOT NULL,
		UpdatedDate DATETIME2 NOT NULL
	);

	CREATE UNIQUE INDEX UX_NebimSchemaObjects_Company_Schema_Object
		ON dbo.NebimSchemaObjects(CompanyId, SchemaName, ObjectName);

	CREATE INDEX IX_NebimSchemaObjects_CompanyId_Domain
		ON dbo.NebimSchemaObjects(CompanyId, [Domain]);
END;

IF OBJECT_ID(N'dbo.NebimSchemaColumns', N'U') IS NULL
BEGIN
	CREATE TABLE dbo.NebimSchemaColumns
	(
		Id UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
		CompanyId UNIQUEIDENTIFIER NOT NULL,
		SchemaObjectId UNIQUEIDENTIFIER NOT NULL,
		ColumnName NVARCHAR(128) NOT NULL,
		DataType NVARCHAR(60) NOT NULL,
		MaxLength INT NOT NULL CONSTRAINT DF_NebimSchemaColumns_MaxLength DEFAULT (0),
		[Precision] INT NOT NULL CONSTRAINT DF_NebimSchemaColumns_Precision DEFAULT (0),
		Scale INT NOT NULL CONSTRAINT DF_NebimSchemaColumns_Scale DEFAULT (0),
		IsNullable BIT NOT NULL CONSTRAINT DF_NebimSchemaColumns_IsNullable DEFAULT (0),
		ColumnOrder INT NOT NULL CONSTRAINT DF_NebimSchemaColumns_ColumnOrder DEFAULT (0),
		BusinessName NVARCHAR(500) NULL,
		[Description] NVARCHAR(1000) NULL,
		IsFilterable BIT NOT NULL CONSTRAINT DF_NebimSchemaColumns_IsFilterable DEFAULT (0),
		IsSortable BIT NOT NULL CONSTRAINT DF_NebimSchemaColumns_IsSortable DEFAULT (0),
		IsGroupable BIT NOT NULL CONSTRAINT DF_NebimSchemaColumns_IsGroupable DEFAULT (0),
		IsMetricSource BIT NOT NULL CONSTRAINT DF_NebimSchemaColumns_IsMetricSource DEFAULT (0),
		IsDateField BIT NOT NULL CONSTRAINT DF_NebimSchemaColumns_IsDateField DEFAULT (0),
		IsAllowed BIT NOT NULL CONSTRAINT DF_NebimSchemaColumns_IsAllowed DEFAULT (1),
		LastSyncedAt DATETIME2 NOT NULL,
		CreatedDate DATETIME2 NOT NULL,
		UpdatedDate DATETIME2 NOT NULL,
		CONSTRAINT FK_NebimSchemaColumns_NebimSchemaObjects
			FOREIGN KEY (SchemaObjectId) REFERENCES dbo.NebimSchemaObjects(Id) ON DELETE CASCADE
	);

	CREATE UNIQUE INDEX UX_NebimSchemaColumns_SchemaObjectId_ColumnName
		ON dbo.NebimSchemaColumns(SchemaObjectId, ColumnName);

	CREATE INDEX IX_NebimSchemaColumns_CompanyId
		ON dbo.NebimSchemaColumns(CompanyId);
END;
