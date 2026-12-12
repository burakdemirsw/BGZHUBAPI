/*
    E-Ticaret SMS (OrderSms) uygulaması: e-ticaret sitesinde (şimdilik Ticimax) durumu değişen siparişlere şirketin SMS
    terminalinden (Telsam / NetGSM) otomatik SMS. Sitenin her sipariş durumu için ayrı metin yazılır.

      dbo.OrderSmsProviderStatuses  e-ticaret sitesinin sipariş durumları ve önerilen metinleri (şirketten bağımsız).
                                    Ticimax kodları WebSiparisDurumlari'dır. MaxOrderAgeHours: sipariş bundan eskiyse
                                    o durumun SMS'i gönderilmez (ör. eski siparişin onaylanmasıyla "siparişiniz alındı"
                                    gitmesin).
      dbo.OrderSmsSettings          şirket başına ayar: açık mı, e-ticaret sitesi ve SMS terminali (CompanyExtensions).
                                    ActivatedDate: uygulamanın açıldığı an; tarama bundan önceye gitmez.
      dbo.OrderSmsTemplates         şirketin bir sitede bir durum için yazdığı SMS metni; satırı olmayan ya da kapalı
                                    durumun SMS'i gönderilmez. (SourceCompanyExtensionId, ProviderStatusCode) benzersizdir.
      dbo.OrderSmsCargoMappings     sitedeki kargo firması → uygulamadaki kargo (ExtensionDefinitions, kargo kategorisi).
                                    Satırlar siparişlerde görülen kargolardan kendiliğinden açılır (IsAutoCreated).
      dbo.OrderSmsSyncStates        e-ticaret sitesi başına son tarama (pencere sonu, sonuç, hata).
      dbo.OrderSmsMessages          gönderim kaydı. (SourceCompanyExtensionId, OrderNumber, ProviderStatusCode)
                                    benzersizdir: aynı sipariş + durum için SMS bir kez açılır. StatusCode:
                                    1 Gönderiliyor, 2 Gönderildi, 3 Başarısız, 4 Takip numarası bekleniyor.

    Kolon boyları OrderSms.Persistance/Context/Configurations/OrderSmsConfigurations.cs ile aynıdır.
    İdempotenttir; tekrar çalıştırılabilir, durum satırları yalnız yoksa eklenir (sonradan elle yapılan değişikliklerin
    üzerine yazılmaz). Çalıştırma: sqlcmd -f 65001

    Geçiş (12.12.2026): ilk sürümde SMS metinleri 5 sabit olaya bağlıydı (dbo.OrderSmsEvents, dbo.OrderSmsStatusMappings).
    O tablolar ve olay kolonlu OrderSmsTemplates / OrderSmsMessages, içlerinde şirket verisi yoksa kaldırılır; veri varsa
    script durur, hiçbir şey silinmez.
*/

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

/* Olay tabanlı ilk sürümden geçiş (yalnız boşsa). */
IF COL_LENGTH(N'dbo.OrderSmsMessages', N'EventCode') IS NOT NULL
   OR COL_LENGTH(N'dbo.OrderSmsTemplates', N'EventCode') IS NOT NULL
BEGIN
    IF COL_LENGTH(N'dbo.OrderSmsMessages', N'EventCode') IS NOT NULL AND EXISTS (SELECT 1 FROM dbo.OrderSmsMessages)
        THROW 50001, N'dbo.OrderSmsMessages olay tabanlı ve kayıt içeriyor; geçiş elle yapılmalı.', 1;
    IF COL_LENGTH(N'dbo.OrderSmsTemplates', N'EventCode') IS NOT NULL AND EXISTS (SELECT 1 FROM dbo.OrderSmsTemplates)
        THROW 50002, N'dbo.OrderSmsTemplates olay tabanlı ve kayıt içeriyor; geçiş elle yapılmalı.', 1;
END
GO

IF COL_LENGTH(N'dbo.OrderSmsMessages', N'EventCode') IS NOT NULL
    DROP TABLE dbo.OrderSmsMessages;
IF COL_LENGTH(N'dbo.OrderSmsTemplates', N'EventCode') IS NOT NULL
    DROP TABLE dbo.OrderSmsTemplates;
IF OBJECT_ID(N'dbo.OrderSmsStatusMappings', N'U') IS NOT NULL
    DROP TABLE dbo.OrderSmsStatusMappings;
IF OBJECT_ID(N'dbo.OrderSmsEvents', N'U') IS NOT NULL
    DROP TABLE dbo.OrderSmsEvents;
GO

IF OBJECT_ID(N'dbo.OrderSmsProviderStatuses', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.OrderSmsProviderStatuses
    (
        Id               UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_OrderSmsProviderStatuses PRIMARY KEY DEFAULT NEWID(),
        ProviderCode     NVARCHAR(50)     NOT NULL,
        StatusCode       NVARCHAR(50)     NOT NULL,
        StatusName       NVARCHAR(100)    NOT NULL,
        Description      NVARCHAR(300)    NULL,
        DefaultTemplate  NVARCHAR(1000)   NOT NULL,
        MaxOrderAgeHours INT              NULL,
        SortOrder        INT              NOT NULL CONSTRAINT DF_OrderSmsProviderStatuses_SortOrder DEFAULT 0,
        IsActive         BIT              NOT NULL CONSTRAINT DF_OrderSmsProviderStatuses_IsActive DEFAULT 1,
        CreatedDate      DATETIME2        NOT NULL CONSTRAINT DF_OrderSmsProviderStatuses_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate      DATETIME2        NOT NULL CONSTRAINT DF_OrderSmsProviderStatuses_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT UQ_OrderSmsProviderStatuses_Status UNIQUE (ProviderCode, StatusCode),
        CONSTRAINT CK_OrderSmsProviderStatuses_MaxOrderAgeHours CHECK (MaxOrderAgeHours IS NULL OR MaxOrderAgeHours > 0)
    );
END
GO

IF OBJECT_ID(N'dbo.OrderSmsSettings', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.OrderSmsSettings
    (
        Id                       UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_OrderSmsSettings PRIMARY KEY DEFAULT NEWID(),
        CompanyId                UNIQUEIDENTIFIER NOT NULL,
        IsEnabled                BIT              NOT NULL CONSTRAINT DF_OrderSmsSettings_IsEnabled DEFAULT 0,
        SourceCompanyExtensionId UNIQUEIDENTIFIER NULL,
        SmsCompanyExtensionId    UNIQUEIDENTIFIER NULL,
        ActivatedDate            DATETIME2        NULL,
        CreatedUserId            UNIQUEIDENTIFIER NULL,
        LastUpdatedUserId        UNIQUEIDENTIFIER NULL,
        CreatedDate              DATETIME2        NOT NULL CONSTRAINT DF_OrderSmsSettings_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate              DATETIME2        NOT NULL CONSTRAINT DF_OrderSmsSettings_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT UQ_OrderSmsSettings_Company UNIQUE (CompanyId),
        CONSTRAINT FK_OrderSmsSettings_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_OrderSmsSettings_SourceExtension FOREIGN KEY (SourceCompanyExtensionId) REFERENCES dbo.CompanyExtensions (Id),
        CONSTRAINT FK_OrderSmsSettings_SmsExtension FOREIGN KEY (SmsCompanyExtensionId) REFERENCES dbo.CompanyExtensions (Id)
    );
END
GO

IF OBJECT_ID(N'dbo.OrderSmsTemplates', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.OrderSmsTemplates
    (
        Id                       UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_OrderSmsTemplates PRIMARY KEY DEFAULT NEWID(),
        CompanyId                UNIQUEIDENTIFIER NOT NULL,
        SourceCompanyExtensionId UNIQUEIDENTIFIER NOT NULL,
        ProviderStatusCode       NVARCHAR(50)     NOT NULL,
        Template                 NVARCHAR(1000)   NOT NULL,
        IsActive                 BIT              NOT NULL CONSTRAINT DF_OrderSmsTemplates_IsActive DEFAULT 0,
        CreatedUserId            UNIQUEIDENTIFIER NULL,
        LastUpdatedUserId        UNIQUEIDENTIFIER NULL,
        CreatedDate              DATETIME2        NOT NULL CONSTRAINT DF_OrderSmsTemplates_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate              DATETIME2        NOT NULL CONSTRAINT DF_OrderSmsTemplates_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT UQ_OrderSmsTemplates_Status UNIQUE (SourceCompanyExtensionId, ProviderStatusCode),
        CONSTRAINT FK_OrderSmsTemplates_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_OrderSmsTemplates_SourceExtension FOREIGN KEY (SourceCompanyExtensionId) REFERENCES dbo.CompanyExtensions (Id)
    );
    CREATE INDEX IX_OrderSmsTemplates_Company ON dbo.OrderSmsTemplates (CompanyId);
END
GO

IF OBJECT_ID(N'dbo.OrderSmsCargoMappings', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.OrderSmsCargoMappings
    (
        Id                       UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_OrderSmsCargoMappings PRIMARY KEY DEFAULT NEWID(),
        CompanyId                UNIQUEIDENTIFIER NOT NULL,
        SourceCompanyExtensionId UNIQUEIDENTIFIER NOT NULL,
        ExternalCargoCode        NVARCHAR(50)     NOT NULL,
        ExternalCargoName        NVARCHAR(150)    NOT NULL,
        CargoExtensionId         UNIQUEIDENTIFIER NULL,
        TrackingUrlTemplate      NVARCHAR(500)    NULL,
        IsAutoCreated            BIT              NOT NULL CONSTRAINT DF_OrderSmsCargoMappings_IsAutoCreated DEFAULT 0,
        LastSeenDate             DATETIME2        NULL,
        LastUpdatedUserId        UNIQUEIDENTIFIER NULL,
        CreatedDate              DATETIME2        NOT NULL CONSTRAINT DF_OrderSmsCargoMappings_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate              DATETIME2        NOT NULL CONSTRAINT DF_OrderSmsCargoMappings_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT UQ_OrderSmsCargoMappings_Code UNIQUE (SourceCompanyExtensionId, ExternalCargoCode),
        CONSTRAINT FK_OrderSmsCargoMappings_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_OrderSmsCargoMappings_SourceExtension FOREIGN KEY (SourceCompanyExtensionId) REFERENCES dbo.CompanyExtensions (Id),
        CONSTRAINT FK_OrderSmsCargoMappings_CargoDefinition FOREIGN KEY (CargoExtensionId) REFERENCES dbo.ExtensionDefinitions (Id)
    );
    CREATE INDEX IX_OrderSmsCargoMappings_Company ON dbo.OrderSmsCargoMappings (CompanyId, SourceCompanyExtensionId);
END
GO

IF OBJECT_ID(N'dbo.OrderSmsSyncStates', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.OrderSmsSyncStates
    (
        Id                       UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_OrderSmsSyncStates PRIMARY KEY DEFAULT NEWID(),
        CompanyId                UNIQUEIDENTIFIER NOT NULL,
        SourceCompanyExtensionId UNIQUEIDENTIFIER NOT NULL,
        LastSyncedDate           DATETIME2        NULL,
        LastRunDate              DATETIME2        NULL,
        LastRunStatus            TINYINT          NULL,
        LastErrorMessage         NVARCHAR(1000)   NULL,
        LastOrderCount           INT              NOT NULL CONSTRAINT DF_OrderSmsSyncStates_LastOrderCount DEFAULT 0,
        CreatedDate              DATETIME2        NOT NULL CONSTRAINT DF_OrderSmsSyncStates_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate              DATETIME2        NOT NULL CONSTRAINT DF_OrderSmsSyncStates_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT UQ_OrderSmsSyncStates_Source UNIQUE (SourceCompanyExtensionId),
        CONSTRAINT CK_OrderSmsSyncStates_Status CHECK (LastRunStatus IS NULL OR LastRunStatus IN (1, 2)),
        CONSTRAINT FK_OrderSmsSyncStates_SourceExtension FOREIGN KEY (SourceCompanyExtensionId) REFERENCES dbo.CompanyExtensions (Id)
    );
END
GO

IF OBJECT_ID(N'dbo.OrderSmsMessages', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.OrderSmsMessages
    (
        Id                       UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_OrderSmsMessages PRIMARY KEY DEFAULT NEWID(),
        CompanyId                UNIQUEIDENTIFIER NOT NULL,
        SourceCompanyExtensionId UNIQUEIDENTIFIER NOT NULL,
        OrderNumber              NVARCHAR(100)    NOT NULL,
        ExternalOrderId          NVARCHAR(50)     NULL,
        ProviderStatusCode       NVARCHAR(50)     NOT NULL,
        ProviderStatusName       NVARCHAR(100)    NULL,
        CustomerName             NVARCHAR(200)    NULL,
        PhoneNumber              NVARCHAR(20)     NULL,
        Message                  NVARCHAR(1000)   NULL,
        SmsProviderCode          NVARCHAR(50)     NULL,
        StatusCode               TINYINT          NOT NULL,
        TryCount                 INT              NOT NULL CONSTRAINT DF_OrderSmsMessages_TryCount DEFAULT 0,
        LastTryDate              DATETIME2        NULL,
        SentDate                 DATETIME2        NULL,
        ProviderMessageId        NVARCHAR(100)    NULL,
        ErrorCode                NVARCHAR(50)     NULL,
        ErrorMessage             NVARCHAR(1000)   NULL,
        CreatedDate              DATETIME2        NOT NULL CONSTRAINT DF_OrderSmsMessages_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate              DATETIME2        NOT NULL CONSTRAINT DF_OrderSmsMessages_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT UQ_OrderSmsMessages_OrderStatus UNIQUE (SourceCompanyExtensionId, OrderNumber, ProviderStatusCode),
        CONSTRAINT CK_OrderSmsMessages_Status CHECK (StatusCode IN (1, 2, 3, 4)),
        CONSTRAINT FK_OrderSmsMessages_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_OrderSmsMessages_SourceExtension FOREIGN KEY (SourceCompanyExtensionId) REFERENCES dbo.CompanyExtensions (Id)
    );
    CREATE INDEX IX_OrderSmsMessages_CompanyCreated ON dbo.OrderSmsMessages (CompanyId, CreatedDate)
        INCLUDE (StatusCode, ProviderStatusCode, SmsProviderCode);
    CREATE INDEX IX_OrderSmsMessages_CompanyStatus ON dbo.OrderSmsMessages (CompanyId, StatusCode) INCLUDE (TryCount, LastTryDate, CreatedDate);
END
GO

/* Ticimax sipariş durumları (WebSiparisDurumlari; 0 Ön Sipariş ve 10 Silinmiş hariç) ve önerilen metinler (yalnız yoksa eklenir). */
INSERT INTO dbo.OrderSmsProviderStatuses (ProviderCode, StatusCode, StatusName, Description, DefaultTemplate, MaxOrderAgeHours, SortOrder)
SELECT v.ProviderCode, v.StatusCode, v.StatusName, v.Description, v.DefaultTemplate, v.MaxOrderAgeHours, v.SortOrder
FROM (VALUES
    (N'ticimax', N'1',  N'Onay Bekliyor',               N'Sipariş sitede oluşup onay beklediğinde. 24 saatten eski siparişlere gönderilmez.',
     N'Sayın {CustomerName}, {OrderNumber} numaralı siparişiniz alınmıştır, onay sürecindedir. {BrandName}', 24, 1),
    (N'ticimax', N'2',  N'Onaylandı',                   N'Sipariş onaylandığında. 24 saatten eski siparişlere gönderilmez.',
     N'Sayın {CustomerName}, {OrderNumber} numaralı siparişiniz onaylanmıştır. Teşekkür ederiz. {BrandName}', 24, 2),
    (N'ticimax', N'3',  N'Ödeme Bekliyor',              N'Havale / EFT gibi ödemesi beklenen siparişte. 24 saatten eski siparişlere gönderilmez.',
     N'Sayın {CustomerName}, {OrderNumber} numaralı siparişiniz ödeme bekliyor. Ödemeniz ulaştığında siparişiniz hazırlanacaktır. {BrandName}', 24, 3),
    (N'ticimax', N'4',  N'Paketleniyor',                N'Sipariş hazırlanmaya başladığında.',
     N'Sayın {CustomerName}, {OrderNumber} numaralı siparişiniz hazırlanıyor. {BrandName}', NULL, 4),
    (N'ticimax', N'5',  N'Tedarik Ediliyor',            N'Siparişteki ürünler tedarik edilirken.',
     N'Sayın {CustomerName}, {OrderNumber} numaralı siparişinizdeki ürünler tedarik ediliyor. {BrandName}', NULL, 5),
    (N'ticimax', N'6',  N'Kargoya Verildi',             N'Sipariş kargoya verildiğinde. Metinde takip numarası varsa SMS, takip numarası siteye girilince gider.',
     N'Sayın {CustomerName}, {OrderNumber} numaralı siparişiniz {CargoCompany} ile kargoya verilmiştir. Takip no: {TrackingNumber} {TrackingUrl} {BrandName}', NULL, 6),
    (N'ticimax', N'7',  N'Teslim Edildi',               N'Sipariş teslim edildiğinde.',
     N'Sayın {CustomerName}, {OrderNumber} numaralı siparişiniz teslim edilmiştir. Bizi tercih ettiğiniz için teşekkür ederiz. {BrandName}', NULL, 7),
    (N'ticimax', N'8',  N'İptal Edildi',                N'Sipariş iptal edildiğinde.',
     N'Sayın {CustomerName}, {OrderNumber} numaralı siparişiniz iptal edilmiştir. {BrandName}', NULL, 8),
    (N'ticimax', N'9',  N'İade Edildi',                 N'Siparişin iadesi yapıldığında.',
     N'Sayın {CustomerName}, {OrderNumber} numaralı siparişinizin iadesi yapılmıştır. {BrandName}', NULL, 9),
    (N'ticimax', N'11', N'İade Talebi Alındı',          N'Müşteri iade talebi oluşturduğunda.',
     N'Sayın {CustomerName}, {OrderNumber} numaralı siparişiniz için iade talebiniz alınmıştır. {BrandName}', NULL, 11),
    (N'ticimax', N'12', N'İade Ulaştı, Ödeme Yapılacak', N'İade edilen ürünler depoya ulaştığında.',
     N'Sayın {CustomerName}, {OrderNumber} numaralı siparişinizin iadesi bize ulaşmıştır; ödemeniz en kısa sürede yapılacaktır. {BrandName}', NULL, 12),
    (N'ticimax', N'13', N'İade Ödemesi Yapıldı',        N'İade ödemesi müşteriye yapıldığında.',
     N'Sayın {CustomerName}, {OrderNumber} numaralı siparişinizin iade ödemesi yapılmıştır. {BrandName}', NULL, 13),
    (N'ticimax', N'14', N'Teslim Öncesi İptal',         N'Sipariş müşteriye ulaşmadan iptal edildiğinde.',
     N'Sayın {CustomerName}, {OrderNumber} numaralı siparişiniz teslimattan önce iptal edilmiştir. {BrandName}', NULL, 14),
    (N'ticimax', N'15', N'İptal Talebi',                N'Müşteri iptal talebi oluşturduğunda.',
     N'Sayın {CustomerName}, {OrderNumber} numaralı siparişiniz için iptal talebiniz alınmıştır. {BrandName}', NULL, 15),
    (N'ticimax', N'16', N'Kısmi İade Talebi',           N'Siparişin bir kısmı için iade talebi oluşturulduğunda.',
     N'Sayın {CustomerName}, {OrderNumber} numaralı siparişinizdeki bazı ürünler için iade talebiniz alınmıştır. {BrandName}', NULL, 16),
    (N'ticimax', N'17', N'Kısmi İade Yapıldı',          N'Siparişin bir kısmının iadesi yapıldığında.',
     N'Sayın {CustomerName}, {OrderNumber} numaralı siparişinizdeki bazı ürünlerin iadesi yapılmıştır. {BrandName}', NULL, 17),
    (N'ticimax', N'18', N'Teslim Edilemedi',            N'Kargo siparişi teslim edemediğinde.',
     N'Sayın {CustomerName}, {OrderNumber} numaralı siparişiniz teslim edilemedi. Bilgi için bizimle iletişime geçebilirsiniz. {BrandName}', NULL, 18)
) AS v (ProviderCode, StatusCode, StatusName, Description, DefaultTemplate, MaxOrderAgeHours, SortOrder)
WHERE NOT EXISTS (
    SELECT 1 FROM dbo.OrderSmsProviderStatuses s
    WHERE s.ProviderCode = v.ProviderCode AND s.StatusCode = v.StatusCode);
GO
