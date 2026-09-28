IF OBJECT_ID(N'dbo.TicimaxApiSettings', N'U') IS NOT NULL DROP TABLE dbo.TicimaxApiSettings;
IF OBJECT_ID(N'dbo.TrendyolApiSettings', N'U') IS NOT NULL DROP TABLE dbo.TrendyolApiSettings;
IF OBJECT_ID(N'dbo.IkasApiSettings', N'U') IS NOT NULL DROP TABLE dbo.IkasApiSettings;
IF OBJECT_ID(N'dbo.ShopifyApiSettings', N'U') IS NOT NULL DROP TABLE dbo.ShopifyApiSettings;
IF OBJECT_ID(N'dbo.ArasCargoApiSettings', N'U') IS NOT NULL DROP TABLE dbo.ArasCargoApiSettings;
IF OBJECT_ID(N'dbo.ArsinCargoApiSettings', N'U') IS NOT NULL DROP TABLE dbo.ArsinCargoApiSettings;
IF OBJECT_ID(N'dbo.HepsijetCargoApiSettings', N'U') IS NOT NULL DROP TABLE dbo.HepsijetCargoApiSettings;
IF OBJECT_ID(N'dbo.KargolaCargoApiSettings', N'U') IS NOT NULL DROP TABLE dbo.KargolaCargoApiSettings;
IF OBJECT_ID(N'dbo.KolayGelsinCargoApiSettings', N'U') IS NOT NULL DROP TABLE dbo.KolayGelsinCargoApiSettings;
IF OBJECT_ID(N'dbo.DhlCargoApiSettings', N'U') IS NOT NULL DROP TABLE dbo.DhlCargoApiSettings;
IF OBJECT_ID(N'dbo.SuratCargoApiSettings', N'U') IS NOT NULL DROP TABLE dbo.SuratCargoApiSettings;
IF OBJECT_ID(N'dbo.YurticiCargoApiSettings', N'U') IS NOT NULL DROP TABLE dbo.YurticiCargoApiSettings;

IF OBJECT_ID(N'dbo.ExtensionDefinitions', N'U') IS NULL
BEGIN
	CREATE TABLE dbo.ExtensionDefinitions
	(
		Id UNIQUEIDENTIFIER NOT NULL,
		Code NVARCHAR(50) NOT NULL,
		Name NVARCHAR(150) NOT NULL,
		Category NVARCHAR(50) NOT NULL,
		PhotoUrl NVARCHAR(600) NULL,
		Mention NVARCHAR(500) NULL,
		IsActive BIT NOT NULL CONSTRAINT DF_ExtensionDefinitions_IsActive DEFAULT(1),
		CreatedDate DATETIME2 NOT NULL,
		UpdatedDate DATETIME2 NOT NULL,
		CONSTRAINT PK_ExtensionDefinitions PRIMARY KEY (Id)
	);

	CREATE UNIQUE INDEX UQ_ExtensionDefinitions_Code ON dbo.ExtensionDefinitions(Code);
END;

IF OBJECT_ID(N'dbo.ExtensionDefinitions', N'U') IS NOT NULL
	AND COL_LENGTH(N'dbo.ExtensionDefinitions', N'PhotoUrl') IS NULL
BEGIN
	ALTER TABLE dbo.ExtensionDefinitions
	ADD PhotoUrl NVARCHAR(600) NULL;
END;

IF OBJECT_ID(N'dbo.ExtensionDefinitions', N'U') IS NOT NULL
	AND COL_LENGTH(N'dbo.ExtensionDefinitions', N'Mention') IS NULL
BEGIN
	ALTER TABLE dbo.ExtensionDefinitions
	ADD Mention NVARCHAR(500) NULL;
END;

IF OBJECT_ID(N'dbo.ExtensionSettingDefinitions', N'U') IS NULL
BEGIN
	CREATE TABLE dbo.ExtensionSettingDefinitions
	(
		Id UNIQUEIDENTIFIER NOT NULL,
		ExtensionId UNIQUEIDENTIFIER NOT NULL,
		[Key] NVARCHAR(120) NOT NULL,
		DisplayName NVARCHAR(150) NOT NULL,
		InputType NVARCHAR(40) NOT NULL,
		IsRequired BIT NOT NULL CONSTRAINT DF_ExtensionSettingDefinitions_IsRequired DEFAULT(0),
		Placeholder NVARCHAR(300) NULL,
		DefaultValue NVARCHAR(1000) NULL,
		SortOrder INT NOT NULL CONSTRAINT DF_ExtensionSettingDefinitions_SortOrder DEFAULT(0),
		IsActive BIT NOT NULL CONSTRAINT DF_ExtensionSettingDefinitions_IsActive DEFAULT(1),
		CreatedDate DATETIME2 NOT NULL,
		UpdatedDate DATETIME2 NOT NULL,
		CONSTRAINT PK_ExtensionSettingDefinitions PRIMARY KEY (Id),
		CONSTRAINT FK_ExtensionSettingDefinitions_ExtensionDefinitions_ExtensionId FOREIGN KEY (ExtensionId) REFERENCES dbo.ExtensionDefinitions(Id)
	);

	CREATE UNIQUE INDEX UQ_ExtensionSettingDefinitions_ExtensionId_Key ON dbo.ExtensionSettingDefinitions(ExtensionId, [Key]);
	CREATE INDEX idx_ExtensionSettingDefinitions_ExtensionId_IsActive_SortOrder ON dbo.ExtensionSettingDefinitions(ExtensionId, IsActive, SortOrder);
END;

IF OBJECT_ID(N'dbo.CompanyExtensions', N'U') IS NULL
BEGIN
	CREATE TABLE dbo.CompanyExtensions
	(
		Id UNIQUEIDENTIFIER NOT NULL,
		CompanyId UNIQUEIDENTIFIER NOT NULL,
		ExtensionId UNIQUEIDENTIFIER NOT NULL,
		IsEnabled BIT NOT NULL CONSTRAINT DF_CompanyExtensions_IsEnabled DEFAULT(1),
		Priority INT NOT NULL CONSTRAINT DF_CompanyExtensions_Priority DEFAULT(0),
		CreatedDate DATETIME2 NOT NULL,
		UpdatedDate DATETIME2 NOT NULL,
		CONSTRAINT PK_CompanyExtensions PRIMARY KEY (Id),
		CONSTRAINT FK_CompanyExtensions_Companies_CompanyId FOREIGN KEY (CompanyId) REFERENCES dbo.Companies(Id),
		CONSTRAINT FK_CompanyExtensions_ExtensionDefinitions_ExtensionId FOREIGN KEY (ExtensionId) REFERENCES dbo.ExtensionDefinitions(Id)
	);

	CREATE UNIQUE INDEX UQ_CompanyExtensions_CompanyId_ExtensionId ON dbo.CompanyExtensions(CompanyId, ExtensionId);
	CREATE INDEX idx_CompanyExtensions_CompanyId_IsEnabled_Priority ON dbo.CompanyExtensions(CompanyId, IsEnabled, Priority DESC);
END;

IF OBJECT_ID(N'dbo.CompanyExtensions', N'U') IS NOT NULL
	AND COL_LENGTH(N'dbo.CompanyExtensions', N'PhotoUrl') IS NOT NULL
BEGIN
	ALTER TABLE dbo.CompanyExtensions
	DROP COLUMN PhotoUrl;
END;

IF OBJECT_ID(N'dbo.CompanyExtensionSettings', N'U') IS NULL
BEGIN
	CREATE TABLE dbo.CompanyExtensionSettings
	(
		Id UNIQUEIDENTIFIER NOT NULL,
		CompanyId UNIQUEIDENTIFIER NOT NULL,
		ExtensionId UNIQUEIDENTIFIER NOT NULL,
		[Key] NVARCHAR(120) NOT NULL,
		[Value] NVARCHAR(4000) NOT NULL,
		CreatedDate DATETIME2 NOT NULL,
		UpdatedDate DATETIME2 NOT NULL,
		CONSTRAINT PK_CompanyExtensionSettings PRIMARY KEY (Id),
		CONSTRAINT FK_CompanyExtensionSettings_Companies_CompanyId FOREIGN KEY (CompanyId) REFERENCES dbo.Companies(Id),
		CONSTRAINT FK_CompanyExtensionSettings_ExtensionDefinitions_ExtensionId FOREIGN KEY (ExtensionId) REFERENCES dbo.ExtensionDefinitions(Id)
	);

	CREATE UNIQUE INDEX UQ_CompanyExtensionSettings_CompanyId_ExtensionId_Key ON dbo.CompanyExtensionSettings(CompanyId, ExtensionId, [Key]);
	CREATE INDEX idx_CompanyExtensionSettings_CompanyId_ExtensionId ON dbo.CompanyExtensionSettings(CompanyId, ExtensionId);
END;

IF COL_LENGTH(N'dbo.AiKnowledge', N'ExtensionId') IS NULL
BEGIN
	ALTER TABLE dbo.AiKnowledge
	ADD ExtensionId UNIQUEIDENTIFIER NULL;
END;

IF EXISTS
(
	SELECT 1
	FROM dbo.AiKnowledge
	WHERE ExtensionId IS NULL
)
BEGIN
	DECLARE @NebimExtensionId UNIQUEIDENTIFIER;
	SELECT TOP(1) @NebimExtensionId = Id
	FROM dbo.ExtensionDefinitions
	WHERE Code = N'nebim';

	IF @NebimExtensionId IS NOT NULL
	BEGIN
		UPDATE dbo.AiKnowledge
		SET ExtensionId = @NebimExtensionId
		WHERE ExtensionId IS NULL;
	END;
END;

IF EXISTS
(
	SELECT 1
	FROM dbo.AiKnowledge
	WHERE ExtensionId IS NULL
)
BEGIN
	RAISERROR(N'AiKnowledge.ExtensionId için varsayılan extension bulunamadı. Önce ExtensionDefinitions içine "nebim" kaydı ekleyin.', 16, 1);
END;

IF NOT EXISTS
(
	SELECT 1
	FROM sys.foreign_keys
	WHERE name = N'FK_AiKnowledge_ExtensionDefinitions_ExtensionId'
)
BEGIN
	ALTER TABLE dbo.AiKnowledge
	ADD CONSTRAINT FK_AiKnowledge_ExtensionDefinitions_ExtensionId
		FOREIGN KEY (ExtensionId)
		REFERENCES dbo.ExtensionDefinitions(Id);
END;

IF NOT EXISTS
(
	SELECT 1
	FROM sys.indexes
	WHERE name = N'idx_AiKnowledge_ExtensionId'
		AND object_id = OBJECT_ID(N'dbo.AiKnowledge')
)
BEGIN
	CREATE INDEX idx_AiKnowledge_ExtensionId ON dbo.AiKnowledge(ExtensionId);
END;

IF EXISTS
(
	SELECT 1
	FROM sys.columns
	WHERE object_id = OBJECT_ID(N'dbo.AiKnowledge')
		AND name = N'ExtensionId'
		AND is_nullable = 1
)
BEGIN
	ALTER TABLE dbo.AiKnowledge
	ALTER COLUMN ExtensionId UNIQUEIDENTIFIER NOT NULL;
END;
