/*
    Eklenti bağlantı tipleri (API, Webhook, MCP ...).

    Kategori eklentinin ne olduğunu (Pazaryeri, Kargo ...), tip nasıl bağlandığını söyler. Bir eklentinin birden
    çok tipi olabilir (Ticimax: API + Webhook), bu yüzden tip eklenti tablosunda kolon değil çapraz tablodur:
      dbo.ExtensionTypes (Code UNIQUE)  ←  dbo.ExtensionDefinitionTypes (ExtensionId, TypeCode)  →  dbo.ExtensionDefinitions

    Başlangıç tipleri: api, webhook, mcp. Bugünkü eklentilerin hepsi karşı sistemin API'sini çağırdığı için
    ilk çalıştırmada bütün eklentilere "api" atanır; webhook / mcp, o bağlantı yazıldığında eklentiye eklenir.
    API'den önce çalıştırılır. İdempotenttir; tekrar çalıştırılabilir (tablo, tip ve bağ tekrar eklenmez).
    Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
GO

-- 1) Tip tablosu
IF OBJECT_ID(N'dbo.ExtensionTypes', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ExtensionTypes
    (
        Id          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_ExtensionTypes PRIMARY KEY DEFAULT NEWID(),
        Code        NVARCHAR(50)     NOT NULL,
        Name        NVARCHAR(150)    NOT NULL,
        Description NVARCHAR(500)    NULL,
        SortOrder   INT              NOT NULL CONSTRAINT DF_ExtensionTypes_SortOrder DEFAULT 0,
        IsActive    BIT              NOT NULL CONSTRAINT DF_ExtensionTypes_IsActive DEFAULT 1,
        CreatedDate DATETIME2        NOT NULL CONSTRAINT DF_ExtensionTypes_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate DATETIME2        NOT NULL CONSTRAINT DF_ExtensionTypes_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT UQ_ExtensionTypes_Code UNIQUE (Code)
    );
END
GO

-- 2) Başlangıç tipleri
INSERT INTO dbo.ExtensionTypes (Id, Code, Name, Description, SortOrder, IsActive, CreatedDate, UpdatedDate)
SELECT NEWID(), v.Code, v.Name, v.Description, v.SortOrder, 1, SYSUTCDATETIME(), SYSUTCDATETIME()
FROM (VALUES
    (N'api',     N'API',     N'Karşı sistemin API''sini biz çağırırız: sipariş, ürün, stok gibi bilgileri çekeriz ya da güncelleriz.', 1),
    (N'webhook', N'Webhook', N'Karşı sistem bir olay olduğunda (sipariş oluştu, durumu değişti) bize bildirim gönderir.',            2),
    (N'mcp',     N'MCP',     N'Model Context Protocol sunucusu: AI, sunucunun sunduğu araçları kod yazmadan kullanır.',              3)
) AS v (Code, Name, Description, SortOrder)
WHERE NOT EXISTS (SELECT 1 FROM dbo.ExtensionTypes t WHERE t.Code = v.Code);
GO

-- 3) Eklenti ↔ tip bağı
IF OBJECT_ID(N'dbo.ExtensionDefinitionTypes', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ExtensionDefinitionTypes
    (
        Id          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_ExtensionDefinitionTypes PRIMARY KEY DEFAULT NEWID(),
        ExtensionId UNIQUEIDENTIFIER NOT NULL,
        TypeCode    NVARCHAR(50)     NOT NULL,
        CreatedDate DATETIME2        NOT NULL CONSTRAINT DF_ExtensionDefinitionTypes_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate DATETIME2        NOT NULL CONSTRAINT DF_ExtensionDefinitionTypes_UpdatedDate DEFAULT SYSUTCDATETIME(),
        -- Eklenti silinince bağları da silinir; bağlı eklentisi olan tip silinmez.
        CONSTRAINT FK_ExtensionDefinitionTypes_ExtensionDefinitions
            FOREIGN KEY (ExtensionId) REFERENCES dbo.ExtensionDefinitions (Id) ON DELETE CASCADE,
        CONSTRAINT FK_ExtensionDefinitionTypes_ExtensionTypes
            FOREIGN KEY (TypeCode) REFERENCES dbo.ExtensionTypes (Code),
        CONSTRAINT UQ_ExtensionDefinitionTypes_ExtensionId_TypeCode UNIQUE (ExtensionId, TypeCode)
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'idx_ExtensionDefinitionTypes_TypeCode' AND object_id = OBJECT_ID(N'dbo.ExtensionDefinitionTypes'))
BEGIN
    CREATE INDEX idx_ExtensionDefinitionTypes_TypeCode ON dbo.ExtensionDefinitionTypes (TypeCode);
END
GO

-- 4) İlk doldurma: bugünkü eklentilerin hepsi API ile çalışır. Yalnız bağ tablosu boşken yapılır; sonradan
--    panelden tipsiz bırakılan eklentiye script tekrar çalışınca "api" geri eklenmez.
IF NOT EXISTS (SELECT 1 FROM dbo.ExtensionDefinitionTypes)
BEGIN
    INSERT INTO dbo.ExtensionDefinitionTypes (Id, ExtensionId, TypeCode, CreatedDate, UpdatedDate)
    SELECT NEWID(), d.Id, N'api', GETDATE(), GETDATE()
    FROM dbo.ExtensionDefinitions d;
END
GO

SELECT t.Code, t.Name, t.SortOrder, t.IsActive,
       (SELECT COUNT(*) FROM dbo.ExtensionDefinitionTypes x WHERE x.TypeCode = t.Code) AS ExtensionCount
FROM dbo.ExtensionTypes t
ORDER BY t.SortOrder;
GO
