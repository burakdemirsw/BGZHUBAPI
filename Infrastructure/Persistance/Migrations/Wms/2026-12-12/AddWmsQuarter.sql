/*
    WmsQuarter: Türkiye mahalle ve köy listesi. Her kayıt WmsDistrict'teki ilçeye kod üzerinden bağlıdır.

      QuarterCode -> TR.M<kaynak no> mahalle, TR.K<kaynak no> köy.
      TownName    -> mahalle ilçe merkezinde değil bir beldedeyse beldenin adı. Aynı ilçede aynı adlı mahalleler
                     bununla ayrılır.
      PostalCode  -> PTT posta kodu.

    Veri Migrations/Wms/SeedWmsQuarters.sql ile yüklenir. Önkoşul: SeedWmsGeography.sql.
    Temiz kurulumda tablo CreateWmsDatabase.sql ile açılır; bu dosya kurulu veritabanı içindir.
    Tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/
USE BgzHub;
GO

SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF OBJECT_ID(N'dbo.WmsQuarter', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsQuarter
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsQuarter PRIMARY KEY DEFAULT NEWID(),
        QuarterCode                 NVARCHAR(30)     NOT NULL,
        DistrictCode                NVARCHAR(30)     NOT NULL,
        QuarterName                 NVARCHAR(100)    NOT NULL,
        TownName                    NVARCHAR(100)    NULL,
        PostalCode                  NVARCHAR(10)     NULL,
        IsVillage                   BIT              NOT NULL DEFAULT 0,
        IsActive                    BIT              NOT NULL DEFAULT 1,
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsQuarter_QuarterCode UNIQUE (QuarterCode),
        CONSTRAINT FK_WmsQuarter_District FOREIGN KEY (DistrictCode) REFERENCES dbo.WmsDistrict (DistrictCode),
        CONSTRAINT FK_WmsQuarter_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsQuarter_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.WmsQuarter') AND name = N'IX_WmsQuarter_DistrictCode_QuarterName')
    CREATE INDEX IX_WmsQuarter_DistrictCode_QuarterName
        ON dbo.WmsQuarter (DistrictCode, QuarterName) INCLUDE (TownName, PostalCode, IsVillage, IsActive);
GO
