/*
	Nebim semantik kural tablosu.
	Domain çıkarımı, çekirdek kolonlar ve kavram-kolon eşleşmeleri bu tablodan okunur.
	Tablo boşsa uygulama varsayılan kural setine düşer.
*/
IF OBJECT_ID('dbo.NebimSemanticRules', 'U') IS NULL
BEGIN
	CREATE TABLE dbo.NebimSemanticRules
	(
		Id          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_NebimSemanticRules PRIMARY KEY,
		CompanyId   UNIQUEIDENTIFIER NOT NULL,
		RuleType    NVARCHAR(50)     NOT NULL,
		RuleKey     NVARCHAR(200)    NOT NULL,
		RuleValue   NVARCHAR(200)    NOT NULL,
		Priority    INT              NOT NULL CONSTRAINT DF_NebimSemanticRules_Priority DEFAULT(0),
		IsActive    BIT              NOT NULL CONSTRAINT DF_NebimSemanticRules_IsActive DEFAULT(1),
		CreatedDate DATETIME2        NOT NULL,
		UpdatedDate DATETIME2        NOT NULL
	);
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_NebimSemanticRules_Company_Type_Key_Value')
BEGIN
	CREATE UNIQUE INDEX UX_NebimSemanticRules_Company_Type_Key_Value
		ON dbo.NebimSemanticRules (CompanyId, RuleType, RuleKey, RuleValue);
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_NebimSemanticRules_Company_IsActive_Priority')
BEGIN
	CREATE INDEX IX_NebimSemanticRules_Company_IsActive_Priority
		ON dbo.NebimSemanticRules (CompanyId, IsActive, Priority);
END
GO
