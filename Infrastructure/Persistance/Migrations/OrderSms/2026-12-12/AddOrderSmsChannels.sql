/*
    E-Ticaret SMS (OrderSms): sipariş kaynağı (siparişin siteye nereden geldiği: sitenin kendisi, mobil uygulaması,
    Trendyol, Hepsiburada …) bazında SMS açma / kapatma. Pazaryeri siparişlerine SMS gönderilmez.

      dbo.OrderSmsProviderChannels  sitenin bilinen sipariş kaynakları (şirketten bağımsız). ChannelKey kaynağın
                                    karşılaştırma anahtarıdır: küçük harf, boşluksuz, Türkçe karaktersiz
                                    ("Ticimax Web" / "TicimaxWeb" → ticimaxweb; OrderSmsChannelKey.Normalize).
                                    IsSmsEnabledByDefault: şirket karar vermediyse SMS gider mi. Yalnız sitenin kendi
                                    kaynaklarında 1'dir. 'unspecified': siparişte kaynak yazmıyor.
      dbo.OrderSmsChannelSettings   şirketin bir sitede gördüğü / seçtiği kaynaklar. IsSmsEnabled NULL: karar verilmedi,
                                    varsayılan geçerli; tabloda olmayan (yeni) kaynakta varsayılan kapalıdır.
                                    (SourceCompanyExtensionId, ChannelKey) benzersizdir.
      dbo.OrderSmsMessages          + ChannelKey: kaynağı sonradan kapatılan siparişin başarısız SMS'i yeniden denenmesin.

    Kolon boyları OrderSms.Persistance/Context/Configurations/OrderSmsConfigurations.cs ile aynıdır.
    İdempotenttir; tekrar çalıştırılabilir, kaynak satırları yalnız yoksa eklenir. API yayınından önce çalıştırılır.
    Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF OBJECT_ID(N'dbo.OrderSmsProviderChannels', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.OrderSmsProviderChannels
    (
        Id                    UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_OrderSmsProviderChannels PRIMARY KEY DEFAULT NEWID(),
        ProviderCode          NVARCHAR(50)     NOT NULL,
        ChannelKey            NVARCHAR(100)    NOT NULL,
        ChannelName           NVARCHAR(100)    NOT NULL,
        IsMarketplace         BIT              NOT NULL CONSTRAINT DF_OrderSmsProviderChannels_IsMarketplace DEFAULT 0,
        IsSmsEnabledByDefault BIT              NOT NULL CONSTRAINT DF_OrderSmsProviderChannels_IsSmsEnabledByDefault DEFAULT 0,
        SortOrder             INT              NOT NULL CONSTRAINT DF_OrderSmsProviderChannels_SortOrder DEFAULT 0,
        IsActive              BIT              NOT NULL CONSTRAINT DF_OrderSmsProviderChannels_IsActive DEFAULT 1,
        CreatedDate           DATETIME2        NOT NULL CONSTRAINT DF_OrderSmsProviderChannels_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate           DATETIME2        NOT NULL CONSTRAINT DF_OrderSmsProviderChannels_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT UQ_OrderSmsProviderChannels_Channel UNIQUE (ProviderCode, ChannelKey)
    );
END
GO

IF OBJECT_ID(N'dbo.OrderSmsChannelSettings', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.OrderSmsChannelSettings
    (
        Id                       UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_OrderSmsChannelSettings PRIMARY KEY DEFAULT NEWID(),
        CompanyId                UNIQUEIDENTIFIER NOT NULL,
        SourceCompanyExtensionId UNIQUEIDENTIFIER NOT NULL,
        ChannelKey               NVARCHAR(100)    NOT NULL,
        ChannelName              NVARCHAR(100)    NOT NULL,
        IsSmsEnabled             BIT              NULL,
        LastSeenDate             DATETIME2        NULL,
        LastUpdatedUserId        UNIQUEIDENTIFIER NULL,
        CreatedDate              DATETIME2        NOT NULL CONSTRAINT DF_OrderSmsChannelSettings_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate              DATETIME2        NOT NULL CONSTRAINT DF_OrderSmsChannelSettings_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT UQ_OrderSmsChannelSettings_Channel UNIQUE (SourceCompanyExtensionId, ChannelKey),
        CONSTRAINT FK_OrderSmsChannelSettings_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_OrderSmsChannelSettings_SourceExtension FOREIGN KEY (SourceCompanyExtensionId) REFERENCES dbo.CompanyExtensions (Id)
    );
END
GO

IF COL_LENGTH(N'dbo.OrderSmsMessages', N'ChannelKey') IS NULL
    ALTER TABLE dbo.OrderSmsMessages ADD ChannelKey NVARCHAR(100) NULL;
GO

INSERT INTO dbo.OrderSmsProviderChannels (ProviderCode, ChannelKey, ChannelName, IsMarketplace, IsSmsEnabledByDefault, SortOrder)
SELECT v.ProviderCode, v.ChannelKey, v.ChannelName, v.IsMarketplace, v.IsSmsEnabledByDefault, v.SortOrder
FROM (VALUES
    /* Sitenin kendi kaynakları */
    (N'ticimax', N'ticimaxweb',    N'Web Sitesi',                    0, 1, 1),
    (N'ticimax', N'ticimaxmobil',  N'Mobil Site',                    0, 1, 2),
    (N'ticimax', N'nativeios',     N'iPhone Uygulaması',             0, 1, 3),
    (N'ticimax', N'nativeandroid', N'Android Uygulaması',            0, 1, 4),
    (N'ticimax', N'ticimaxpanel',  N'Ticimax Paneli (elle sipariş)', 0, 1, 5),
    /* E-Ticaret AI Asistanı'nın eski kaynağı; yenisi "BGZHUB" (2026-12-13/AddBgzhubOrderSmsChannel.sql) */
    (N'ticimax', N'web',           N'E-Ticaret AI Asistanı',         0, 1, 6),
    (N'ticimax', N'unspecified',   N'Kaynağı Belirtilmemiş',         0, 0, 7),
    /* Pazaryerleri */
    (N'ticimax', N'trendyol',      N'Trendyol',                      1, 0, 20),
    (N'ticimax', N'hepsiburada',   N'Hepsiburada',                   1, 0, 21),
    (N'ticimax', N'n11',           N'N11',                           1, 0, 22),
    (N'ticimax', N'amazon',        N'Amazon',                        1, 0, 23),
    (N'ticimax', N'ciceksepeti',   N'Çiçeksepeti',                   1, 0, 24),
    (N'ticimax', N'pazarama',      N'Pazarama',                      1, 0, 25),
    (N'ticimax', N'pttavm',        N'PttAVM',                        1, 0, 26),
    (N'ticimax', N'idefix',        N'idefix',                        1, 0, 27),
    (N'ticimax', N'boyner',        N'Boyner',                        1, 0, 28),
    (N'ticimax', N'beymen',        N'Beymen',                        1, 0, 29)
) AS v (ProviderCode, ChannelKey, ChannelName, IsMarketplace, IsSmsEnabledByDefault, SortOrder)
WHERE NOT EXISTS (
    SELECT 1 FROM dbo.OrderSmsProviderChannels c
    WHERE c.ProviderCode = v.ProviderCode AND c.ChannelKey = v.ChannelKey);
GO
