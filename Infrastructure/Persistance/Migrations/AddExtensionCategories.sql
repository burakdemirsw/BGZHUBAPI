/*
    Extension kategorisini metin kolonundan kod tablosuna taşır.

    Önce: dbo.ExtensionDefinitions.Category NVARCHAR(50) — her satırda kategori adı tekrar ediyordu.
    Sonra: dbo.ExtensionCategories (Code UNIQUE) + ExtensionDefinitions.CategoryCode → FK.

    Mevcut Category değerleri kategori tablosuna taşınır (küçük harfe indirilmiş kod ile),
    satırlar yeni koda bağlanır ve eski kolon düşürülür. Script tekrar çalıştırılabilir.
*/

SET XACT_ABORT ON;
GO

-- 1) Kategori tablosu
IF OBJECT_ID(N'dbo.ExtensionCategories', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ExtensionCategories
    (
        Id          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_ExtensionCategories PRIMARY KEY DEFAULT NEWID(),
        Code        NVARCHAR(50)     NOT NULL,
        Name        NVARCHAR(150)    NOT NULL,
        Description NVARCHAR(500)    NULL,
        PhotoUrl    NVARCHAR(600)    NULL,
        SortOrder   INT              NOT NULL CONSTRAINT DF_ExtensionCategories_SortOrder DEFAULT 0,
        IsActive    BIT              NOT NULL CONSTRAINT DF_ExtensionCategories_IsActive DEFAULT 1,
        CreatedDate DATETIME2        NOT NULL CONSTRAINT DF_ExtensionCategories_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate DATETIME2        NOT NULL CONSTRAINT DF_ExtensionCategories_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT UQ_ExtensionCategories_Code UNIQUE (Code)
    );
END
GO

-- 2) Mevcut kategori adlarını tabloya taşı (kod = küçük harfli ad)
IF COL_LENGTH(N'dbo.ExtensionDefinitions', N'Category') IS NOT NULL
BEGIN
    INSERT INTO dbo.ExtensionCategories (Id, Code, Name, SortOrder, IsActive, CreatedDate, UpdatedDate)
    SELECT NEWID(), LOWER(LTRIM(RTRIM(d.Category))), MAX(LTRIM(RTRIM(d.Category))), 0, 1, SYSUTCDATETIME(), SYSUTCDATETIME()
    FROM dbo.ExtensionDefinitions d
    WHERE NULLIF(LTRIM(RTRIM(d.Category)), N'') IS NOT NULL
      AND NOT EXISTS (SELECT 1 FROM dbo.ExtensionCategories c WHERE c.Code = LOWER(LTRIM(RTRIM(d.Category))))
    GROUP BY LOWER(LTRIM(RTRIM(d.Category)));
END
GO

-- Kategorisiz satır kalmasın: bilinmeyenler "other" altında toplanır.
IF NOT EXISTS (SELECT 1 FROM dbo.ExtensionCategories WHERE Code = N'other')
BEGIN
    INSERT INTO dbo.ExtensionCategories (Id, Code, Name, Description, SortOrder, IsActive, CreatedDate, UpdatedDate)
    VALUES (NEWID(), N'other', N'Diğer', N'Kategorisi belirtilmemiş extension tanımları.', 999, 1, SYSUTCDATETIME(), SYSUTCDATETIME());
END
GO

-- 3) CategoryCode kolonu
IF COL_LENGTH(N'dbo.ExtensionDefinitions', N'CategoryCode') IS NULL
BEGIN
    ALTER TABLE dbo.ExtensionDefinitions ADD CategoryCode NVARCHAR(50) NULL;
END
GO

IF COL_LENGTH(N'dbo.ExtensionDefinitions', N'Category') IS NOT NULL
BEGIN
    UPDATE dbo.ExtensionDefinitions
    SET CategoryCode = LOWER(LTRIM(RTRIM(Category)))
    WHERE CategoryCode IS NULL AND NULLIF(LTRIM(RTRIM(Category)), N'') IS NOT NULL;
END
GO

UPDATE dbo.ExtensionDefinitions SET CategoryCode = N'other' WHERE CategoryCode IS NULL;
GO

-- 4) Kolonu zorunlu yap ve FK'yı kur
IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'dbo.ExtensionDefinitions') AND name = N'CategoryCode' AND is_nullable = 1)
BEGIN
    ALTER TABLE dbo.ExtensionDefinitions ALTER COLUMN CategoryCode NVARCHAR(50) NOT NULL;
END
GO

IF OBJECT_ID(N'dbo.FK_ExtensionDefinitions_ExtensionCategories', N'F') IS NULL
BEGIN
    ALTER TABLE dbo.ExtensionDefinitions
        ADD CONSTRAINT FK_ExtensionDefinitions_ExtensionCategories
        FOREIGN KEY (CategoryCode) REFERENCES dbo.ExtensionCategories (Code);
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'idx_ExtensionDefinitions_CategoryCode' AND object_id = OBJECT_ID(N'dbo.ExtensionDefinitions'))
BEGIN
    CREATE INDEX idx_ExtensionDefinitions_CategoryCode ON dbo.ExtensionDefinitions (CategoryCode);
END
GO

-- 5) Eski metin kolonunu düşür
IF COL_LENGTH(N'dbo.ExtensionDefinitions', N'Category') IS NOT NULL
BEGIN
    ALTER TABLE dbo.ExtensionDefinitions DROP COLUMN Category;
END
GO
