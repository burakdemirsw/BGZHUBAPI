/*
    WmsClaimStatus + WmsClaimStatusDesc → tek tablo (WmsClaimStatus).

    İade durumunun adı ayrı açıklama tablosunda tutulmaz: StatusDescription kolonu kod tablosuna
    taşınır, mevcut TR açıklamaları oraya kopyalanır ve dbo.WmsClaimStatusDesc düşürülür.
    Açıklaması olmayan durumlar için kod metni yazılır (kolon NOT NULL).

    Kurulu veritabanı için çalıştırılır (yeni kurulumda CreateWmsDatabase.sql zaten tek tablo açar).
    Script tekrar çalıştırılabilir.
*/
USE NebimAI;
GO

SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON;
GO

IF COL_LENGTH(N'dbo.WmsClaimStatus', N'StatusDescription') IS NULL
    ALTER TABLE dbo.WmsClaimStatus ADD StatusDescription NVARCHAR(100) NULL;
GO

-- Ad önce açıklama tablosundan (TR) okunur; yoksa kodun kendisi yazılır.
IF OBJECT_ID(N'dbo.WmsClaimStatusDesc', N'U') IS NOT NULL
    EXEC(N'UPDATE s
           SET StatusDescription = d.StatusDescription
           FROM dbo.WmsClaimStatus s
           JOIN dbo.WmsClaimStatusDesc d ON d.StatusCode = s.StatusCode AND d.LangCode = N''TR''
           WHERE s.StatusDescription IS NULL;');
GO

UPDATE dbo.WmsClaimStatus
SET StatusDescription = CONVERT(NVARCHAR(100), StatusCode)
WHERE StatusDescription IS NULL;
GO

IF EXISTS (SELECT 1 FROM sys.columns
           WHERE object_id = OBJECT_ID(N'dbo.WmsClaimStatus') AND name = N'StatusDescription' AND is_nullable = 1)
    ALTER TABLE dbo.WmsClaimStatus ALTER COLUMN StatusDescription NVARCHAR(100) NOT NULL;
GO

IF OBJECT_ID(N'dbo.WmsClaimStatusDesc', N'U') IS NOT NULL
    DROP TABLE dbo.WmsClaimStatusDesc;
GO
