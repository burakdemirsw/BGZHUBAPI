/*
    Akıllı Uyarılar: e-ticaret sitesi ve pazaryerinde dikkat gerektiren durumları (çok satan ürün tükendi, kargo süresi
    doluyor …) bulup bildiren uygulama.

      dbo.SmartAlertSettings      Şirketin uygulama ayarı (açık / kapalı), şirket başına tek satır.
      dbo.SmartAlertSources       İzlenen satış kanalı ve okuma durumu, eklenti başına tek satır.
      dbo.SmartAlertRuleSettings  Uyarının şirkette açık / kapalı seçimi. Satır yoksa uyarı açıktır.
      dbo.SmartAlertRuleValues    Uyarının sınırları (ör. kaç günde biterse). Satır yoksa koddaki varsayılan geçer.
      dbo.SmartAlertOrders        Kanaldan okunan siparişin özeti. Müşteri adı, telefonu, adresi tutulmaz. 75 gün saklanır.
      dbo.SmartAlertOrderLines    Siparişin ürünleri; ProductId ürün taramasında dolar.
      dbo.SmartAlertProducts      Sitedeki ürünün son okunan stoğu ve fiyatı.
      dbo.SmartAlerts             Gerçekleşen uyarılar. Düzelmemiş uyarılarda şirket + uyarı + konu tekildir.

    Durum ve uyarı kodları: Core/SmartAlerts.Domain/Constants/SmartAlertCodes.cs. Kolon boyları
    Infrastructure/SmartAlerts.Persistance/Context/Configurations/SmartAlertConfigurations.cs ile aynıdır.

    İdempotenttir. API açılırken çalışır (gömülü: SmartAlerts.Tables.sql, AppSchemaInstaller). GO ve süslü ayraç kullanılmaz
    (EF, script'i biçim metni olarak okur). Menü, uygulama kaydı ve lisans ayrı script'tedir: AddSmartAlertsMenus.sql.
*/
SET QUOTED_IDENTIFIER ON;
SET XACT_ABORT ON;
SET NOCOUNT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    IF OBJECT_ID(N'dbo.SmartAlertSettings', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.SmartAlertSettings
        (
            Id             UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_SmartAlertSettings PRIMARY KEY DEFAULT NEWID(),
            CompanyId      UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_SmartAlertSettings_Companies REFERENCES dbo.Companies (Id),
            IsEnabled      BIT              NOT NULL CONSTRAINT DF_SmartAlertSettings_IsEnabled DEFAULT 0,
            ActivatedDate  DATETIME2        NULL,
            CreatedDate    DATETIME2        NOT NULL CONSTRAINT DF_SmartAlertSettings_CreatedDate DEFAULT SYSUTCDATETIME(),
            UpdatedDate    DATETIME2        NOT NULL CONSTRAINT DF_SmartAlertSettings_UpdatedDate DEFAULT SYSUTCDATETIME()
        );
        CREATE UNIQUE INDEX UX_SmartAlertSettings_CompanyId ON dbo.SmartAlertSettings (CompanyId);
    END

    IF OBJECT_ID(N'dbo.SmartAlertSources', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.SmartAlertSources
        (
            Id                      UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_SmartAlertSources PRIMARY KEY DEFAULT NEWID(),
            CompanyId               UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_SmartAlertSources_Companies REFERENCES dbo.Companies (Id),
            CompanyExtensionId      UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_SmartAlertSources_CompanyExtensions REFERENCES dbo.CompanyExtensions (Id) ON DELETE CASCADE,
            IsEnabled               BIT              NOT NULL CONSTRAINT DF_SmartAlertSources_IsEnabled DEFAULT 1,
            OrdersCoveredFrom       DATETIME2        NULL,
            LastOrderRunDate        DATETIME2        NULL,
            LastOrderSuccessDate    DATETIME2        NULL,
            OrderFailureCount       INT              NOT NULL CONSTRAINT DF_SmartAlertSources_OrderFailureCount DEFAULT 0,
            LastOrderError          NVARCHAR(500)    NULL,
            LastProductRunDate      DATETIME2        NULL,
            LastProductSuccessDate  DATETIME2        NULL,
            ProductFailureCount     INT              NOT NULL CONSTRAINT DF_SmartAlertSources_ProductFailureCount DEFAULT 0,
            LastProductError        NVARCHAR(500)    NULL,
            CreatedDate             DATETIME2        NOT NULL CONSTRAINT DF_SmartAlertSources_CreatedDate DEFAULT SYSUTCDATETIME(),
            UpdatedDate             DATETIME2        NOT NULL CONSTRAINT DF_SmartAlertSources_UpdatedDate DEFAULT SYSUTCDATETIME()
        );
        CREATE UNIQUE INDEX UX_SmartAlertSources_CompanyExtensionId ON dbo.SmartAlertSources (CompanyExtensionId);
        CREATE INDEX IX_SmartAlertSources_CompanyId ON dbo.SmartAlertSources (CompanyId);
    END

    IF OBJECT_ID(N'dbo.SmartAlertRuleSettings', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.SmartAlertRuleSettings
        (
            Id           UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_SmartAlertRuleSettings PRIMARY KEY DEFAULT NEWID(),
            CompanyId    UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_SmartAlertRuleSettings_Companies REFERENCES dbo.Companies (Id),
            RuleCode     NVARCHAR(50)     NOT NULL,
            IsEnabled    BIT              NOT NULL CONSTRAINT DF_SmartAlertRuleSettings_IsEnabled DEFAULT 1,
            CreatedDate  DATETIME2        NOT NULL CONSTRAINT DF_SmartAlertRuleSettings_CreatedDate DEFAULT SYSUTCDATETIME(),
            UpdatedDate  DATETIME2        NOT NULL CONSTRAINT DF_SmartAlertRuleSettings_UpdatedDate DEFAULT SYSUTCDATETIME()
        );
        CREATE UNIQUE INDEX UX_SmartAlertRuleSettings_Company_Rule ON dbo.SmartAlertRuleSettings (CompanyId, RuleCode);
    END

    IF OBJECT_ID(N'dbo.SmartAlertRuleValues', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.SmartAlertRuleValues
        (
            Id            UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_SmartAlertRuleValues PRIMARY KEY DEFAULT NEWID(),
            CompanyId     UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_SmartAlertRuleValues_Companies REFERENCES dbo.Companies (Id),
            RuleCode      NVARCHAR(50)     NOT NULL,
            ParameterKey  NVARCHAR(50)     NOT NULL,
            Value         INT              NOT NULL,
            CreatedDate   DATETIME2        NOT NULL CONSTRAINT DF_SmartAlertRuleValues_CreatedDate DEFAULT SYSUTCDATETIME(),
            UpdatedDate   DATETIME2        NOT NULL CONSTRAINT DF_SmartAlertRuleValues_UpdatedDate DEFAULT SYSUTCDATETIME()
        );
        CREATE UNIQUE INDEX UX_SmartAlertRuleValues_Company_Rule_Key ON dbo.SmartAlertRuleValues (CompanyId, RuleCode, ParameterKey);
    END

    IF OBJECT_ID(N'dbo.SmartAlertProducts', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.SmartAlertProducts
        (
            Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_SmartAlertProducts PRIMARY KEY DEFAULT NEWID(),
            CompanyId           UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_SmartAlertProducts_Companies REFERENCES dbo.Companies (Id),
            CompanyExtensionId  UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_SmartAlertProducts_CompanyExtensions REFERENCES dbo.CompanyExtensions (Id) ON DELETE CASCADE,
            ExternalProductId   NVARCHAR(100)    NOT NULL,
            Name                NVARCHAR(300)    NOT NULL,
            ProductUrl          NVARCHAR(500)    NULL,
            IsActive            BIT              NOT NULL CONSTRAINT DF_SmartAlertProducts_IsActive DEFAULT 1,
            IsRemoved           BIT              NOT NULL CONSTRAINT DF_SmartAlertProducts_IsRemoved DEFAULT 0,
            StockQuantity       INT              NOT NULL CONSTRAINT DF_SmartAlertProducts_StockQuantity DEFAULT 0,
            SellsWithoutStock   BIT              NOT NULL CONSTRAINT DF_SmartAlertProducts_SellsWithoutStock DEFAULT 0,
            Price               DECIMAL(18, 2)   NULL,
            CurrencyCode        NVARCHAR(3)      NULL,
            ReferencePrice      DECIMAL(18, 2)   NULL,
            ReferencePriceDate  DATETIME2        NULL,
            CreatedDate         DATETIME2        NOT NULL CONSTRAINT DF_SmartAlertProducts_CreatedDate DEFAULT SYSUTCDATETIME(),
            UpdatedDate         DATETIME2        NOT NULL CONSTRAINT DF_SmartAlertProducts_UpdatedDate DEFAULT SYSUTCDATETIME()
        );
        CREATE UNIQUE INDEX UX_SmartAlertProducts_Extension_ExternalId ON dbo.SmartAlertProducts (CompanyExtensionId, ExternalProductId);
        CREATE INDEX IX_SmartAlertProducts_Company_ReferencePriceDate ON dbo.SmartAlertProducts (CompanyId, ReferencePriceDate);
    END

    IF OBJECT_ID(N'dbo.SmartAlertOrders', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.SmartAlertOrders
        (
            Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_SmartAlertOrders PRIMARY KEY DEFAULT NEWID(),
            CompanyId           UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_SmartAlertOrders_Companies REFERENCES dbo.Companies (Id),
            CompanyExtensionId  UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_SmartAlertOrders_CompanyExtensions REFERENCES dbo.CompanyExtensions (Id) ON DELETE CASCADE,
            SourceOrderKey      NVARCHAR(100)    NOT NULL,
            OrderNumber         NVARCHAR(100)    NOT NULL,
            OrderDate           DATETIME2        NOT NULL,
            StatusCode          TINYINT          NOT NULL CONSTRAINT DF_SmartAlertOrders_StatusCode DEFAULT 0,
            ShipByDate          DATETIME2        NULL,
            CreatedDate         DATETIME2        NOT NULL CONSTRAINT DF_SmartAlertOrders_CreatedDate DEFAULT SYSUTCDATETIME(),
            UpdatedDate         DATETIME2        NOT NULL CONSTRAINT DF_SmartAlertOrders_UpdatedDate DEFAULT SYSUTCDATETIME()
        );
        CREATE UNIQUE INDEX UX_SmartAlertOrders_Extension_Key ON dbo.SmartAlertOrders (CompanyExtensionId, SourceOrderKey);
        CREATE INDEX IX_SmartAlertOrders_Extension_OrderDate ON dbo.SmartAlertOrders (CompanyExtensionId, OrderDate) INCLUDE (OrderNumber);
        CREATE INDEX IX_SmartAlertOrders_Company_OrderDate ON dbo.SmartAlertOrders (CompanyId, OrderDate) INCLUDE (StatusCode);
        -- Kargoya verilmeyi bekleyen siparişler (StatusCode 1)
        CREATE INDEX IX_SmartAlertOrders_Extension_ShipByDate ON dbo.SmartAlertOrders (CompanyExtensionId, ShipByDate)
            INCLUDE (OrderNumber, SourceOrderKey) WHERE StatusCode = 1;
    END

    IF OBJECT_ID(N'dbo.SmartAlertOrderLines', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.SmartAlertOrderLines
        (
            Id                 UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_SmartAlertOrderLines PRIMARY KEY DEFAULT NEWID(),
            OrderId            UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_SmartAlertOrderLines_Orders REFERENCES dbo.SmartAlertOrders (Id) ON DELETE CASCADE,
            CompanyId          UNIQUEIDENTIFIER NOT NULL,
            -- dbo.SmartAlertProducts.Id; site kaldırılınca ürünleri silinir, satır kalır (yabancı anahtar yok)
            ProductId          UNIQUEIDENTIFIER NULL,
            ExternalProductId  NVARCHAR(100)    NULL,
            Barcode            NVARCHAR(100)    NULL,
            StockCode          NVARCHAR(100)    NULL,
            ProductName        NVARCHAR(300)    NULL,
            Quantity           INT              NOT NULL,
            CancelledQuantity  INT              NOT NULL CONSTRAINT DF_SmartAlertOrderLines_CancelledQuantity DEFAULT 0,
            CreatedDate        DATETIME2        NOT NULL CONSTRAINT DF_SmartAlertOrderLines_CreatedDate DEFAULT SYSUTCDATETIME(),
            UpdatedDate        DATETIME2        NOT NULL CONSTRAINT DF_SmartAlertOrderLines_UpdatedDate DEFAULT SYSUTCDATETIME()
        );
        CREATE INDEX IX_SmartAlertOrderLines_OrderId ON dbo.SmartAlertOrderLines (OrderId) INCLUDE (ProductId, Quantity, CancelledQuantity);
        CREATE INDEX IX_SmartAlertOrderLines_Company_Product ON dbo.SmartAlertOrderLines (CompanyId, ProductId) INCLUDE (OrderId, Quantity, CancelledQuantity);
        CREATE INDEX IX_SmartAlertOrderLines_Company_Barcode ON dbo.SmartAlertOrderLines (CompanyId, Barcode) INCLUDE (OrderId, ProductId, Quantity, CancelledQuantity);
    END

    IF OBJECT_ID(N'dbo.SmartAlerts', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.SmartAlerts
        (
            Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_SmartAlerts PRIMARY KEY DEFAULT NEWID(),
            CompanyId           UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_SmartAlerts_Companies REFERENCES dbo.Companies (Id),
            RuleCode            NVARCHAR(50)     NOT NULL,
            SubjectKey          NVARCHAR(120)    NOT NULL,
            CompanyExtensionId  UNIQUEIDENTIFIER NULL CONSTRAINT FK_SmartAlerts_CompanyExtensions REFERENCES dbo.CompanyExtensions (Id) ON DELETE CASCADE,
            Title               NVARCHAR(300)    NOT NULL,
            Detail              NVARCHAR(500)    NOT NULL,
            LinkUrl             NVARCHAR(500)    NULL,
            ResolvedDate        DATETIME2        NULL,
            DismissedDate       DATETIME2        NULL,
            DismissedByUserId   UNIQUEIDENTIFIER NULL,
            NotifiedDate        DATETIME2        NULL,
            CreatedDate         DATETIME2        NOT NULL CONSTRAINT DF_SmartAlerts_CreatedDate DEFAULT SYSUTCDATETIME(),
            UpdatedDate         DATETIME2        NOT NULL CONSTRAINT DF_SmartAlerts_UpdatedDate DEFAULT SYSUTCDATETIME()
        );
        CREATE UNIQUE INDEX UX_SmartAlerts_Open ON dbo.SmartAlerts (CompanyId, RuleCode, SubjectKey) WHERE ResolvedDate IS NULL;
        CREATE INDEX IX_SmartAlerts_Company_CreatedDate ON dbo.SmartAlerts (CompanyId, CreatedDate DESC);
        CREATE INDEX IX_SmartAlerts_Company_Rule_NotifiedDate ON dbo.SmartAlerts (CompanyId, RuleCode, NotifiedDate) INCLUDE (SubjectKey);
    END

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;
    THROW;
END CATCH
