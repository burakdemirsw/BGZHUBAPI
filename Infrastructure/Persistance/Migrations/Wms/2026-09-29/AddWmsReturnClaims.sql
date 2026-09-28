/*
    WmsReturnClaims / WmsReturnClaimLines: e-ticaret sitesi siparişlerinin iade kaydı.

    WmsClaims pazaryerinden gelen iade talebini taşır; bu belge kendi sitemizdeki (ikas, shopify,
    ticimax, ideasoft) bir siparişin iadesidir: sipariş zorunludur, belge numarası WmsCodeSequences'ten
    üretilir ('ReturnClaim'), iade edilecek ürünler satırlardadır ve sebep satır bazındadır.

    Sipariş ve ürün WMS'e aktarılmamış olabilir: OrderHeaderId / ItemCode opsiyoneldir, sağlayıcıdaki
    sipariş numarası (OrderNumber) ve stok kodu (SourceItemCode) her zaman yazılır.

    Belge sadeleştirilmiştir: tutar ve depo/yerleştirme alanları taşınmaz — tutar sipariş satırından,
    depo bilgisi iade kabul edildiğinde açılan depo belgesinden okunur.

    Belgeyi müşteri açar: oturum kullanıcısı yoktur, bu yüzden audit kullanıcı kolonları yerine
    isteğin IP'si (CreatedIp) tutulur.

    Önkoşul: AddWmsReturnReasons.sql (dbo.WmsReturnReasons) ve AddWmsAfterReturnActions.sql
    (dbo.WmsAfterReturnActions) çalıştırılmış olmalı.
    Kurulu veritabanı için çalıştırılır (yeni kurulumda CreateWmsDatabase.sql zaten içerir).
    Script tekrar çalıştırılabilir.
*/
USE NebimAI;
GO

SET NOCOUNT ON;

IF OBJECT_ID(N'dbo.WmsReturnReasons', N'U') IS NULL
BEGIN
    RAISERROR(N'dbo.WmsReturnReasons yok; once AddWmsReturnReasons.sql calistirilmali.', 16, 1);
    SET NOEXEC ON;
END
GO

IF OBJECT_ID(N'dbo.WmsAfterReturnActions', N'U') IS NULL
BEGIN
    RAISERROR(N'dbo.WmsAfterReturnActions yok; once AddWmsAfterReturnActions.sql calistirilmali.', 16, 1);
    SET NOEXEC ON;
END
GO

IF OBJECT_ID(N'dbo.WmsReturnClaims', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsReturnClaims
    (
        Id                      UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsReturnClaims PRIMARY KEY DEFAULT NEWID(),
        CompanyId               UNIQUEIDENTIFIER NOT NULL,
        ClaimNumber             NVARCHAR(30)     NOT NULL,

        OrderNumber             NVARCHAR(100)    NOT NULL,
        OrderHeaderId           UNIQUEIDENTIFIER NULL,
        CustomerTypeCode        TINYINT          NULL,
        CustomerCode            NVARCHAR(30)     NULL,

        ExtensionCode           NVARCHAR(50)     NOT NULL,
        CompanyExtensionId      UNIQUEIDENTIFIER NULL,
        ExternalClaimId         NVARCHAR(100)    NULL,
        SyncSource              TINYINT          NOT NULL DEFAULT 3,

        ClaimDate               DATETIME2        NOT NULL,
        StatusCode              TINYINT          NOT NULL DEFAULT 0,
        ReturnReasonCode        NVARCHAR(10)     NULL,
        AfterReturnActionCode   NVARCHAR(10)     NULL,
        CustomerNote            NVARCHAR(2000)   NULL,
        SourceLastModifiedDate  DATETIME2        NULL,
        PayloadHash             CHAR(64)         NULL,

        CargoExtensionId        UNIQUEIDENTIFIER NULL,
        DeliveryCompanyCode     NVARCHAR(10)     NULL,
        CargoTrackingNumber     NVARCHAR(100)    NULL,
        CargoTrackingLink       NVARCHAR(1000)   NULL,
        CargoSenderNumber       NVARCHAR(100)    NULL,
        ReceivedDate            DATETIME2        NULL,
        ReceivedByUserId        UNIQUEIDENTIFIER NULL,

        Note                    NVARCHAR(2000)   NULL,
        LastSyncedDate          DATETIME2        NOT NULL DEFAULT SYSUTCDATETIME(),
        CreatedIp               NVARCHAR(45)     NULL,
        CreatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        UpdatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsReturnClaims_Number UNIQUE (CompanyId, ClaimNumber),
        CONSTRAINT FK_WmsReturnClaims_Orders FOREIGN KEY (OrderHeaderId) REFERENCES dbo.WmsOrders (OrderHeaderId),
        CONSTRAINT FK_WmsReturnClaims_Customers FOREIGN KEY (CompanyId, CustomerTypeCode, CustomerCode) REFERENCES dbo.WmsCustomers (CompanyId, CustomerTypeCode, CustomerCode),
        CONSTRAINT FK_WmsReturnClaims_DeliveryCompany FOREIGN KEY (CompanyId, DeliveryCompanyCode) REFERENCES dbo.WmsDeliveryCompany (CompanyId, DeliveryCompanyCode),
        CONSTRAINT FK_WmsReturnClaims_Status FOREIGN KEY (StatusCode) REFERENCES dbo.WmsClaimStatus (StatusCode),
        CONSTRAINT FK_WmsReturnClaims_ReturnReasons FOREIGN KEY (CompanyId, ReturnReasonCode) REFERENCES dbo.WmsReturnReasons (CompanyId, ReturnCode),
        CONSTRAINT FK_WmsReturnClaims_AfterReturnActions FOREIGN KEY (CompanyId, AfterReturnActionCode) REFERENCES dbo.WmsAfterReturnActions (CompanyId, ActionCode),
        CONSTRAINT FK_WmsReturnClaims_Extension FOREIGN KEY (ExtensionCode) REFERENCES dbo.ExtensionDefinitions (Code),
        CONSTRAINT FK_WmsReturnClaims_CargoExtension FOREIGN KEY (CargoExtensionId) REFERENCES dbo.ExtensionDefinitions (Id),
        CONSTRAINT FK_WmsReturnClaims_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsReturnClaims_ReceivedByUser FOREIGN KEY (ReceivedByUserId) REFERENCES dbo.Users (Id)
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.WmsReturnClaims') AND name = N'IX_WmsReturnClaims_Order')
    CREATE INDEX IX_WmsReturnClaims_Order ON dbo.WmsReturnClaims (CompanyId, OrderNumber);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.WmsReturnClaims') AND name = N'IX_WmsReturnClaims_Status')
    CREATE INDEX IX_WmsReturnClaims_Status ON dbo.WmsReturnClaims (CompanyId, StatusCode, ClaimDate);

-- Elle açılan iadede ExternalClaimId boştur; kısıt yalnızca siteden gelen kayıtlarda işler.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.WmsReturnClaims') AND name = N'UQ_WmsReturnClaims_Source')
    CREATE UNIQUE INDEX UQ_WmsReturnClaims_Source
        ON dbo.WmsReturnClaims (CompanyId, ExtensionCode, ExternalClaimId)
        WHERE ExternalClaimId IS NOT NULL;
GO

IF OBJECT_ID(N'dbo.WmsReturnClaimLines', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsReturnClaimLines
    (
        ReturnClaimLineId UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsReturnClaimLines PRIMARY KEY DEFAULT NEWID(),
        ClaimHeaderId           UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_WmsReturnClaimLines_Headers REFERENCES dbo.WmsReturnClaims (Id) ON DELETE CASCADE,
        CompanyId               UNIQUEIDENTIFIER NOT NULL,
        SortOrder               INT              NOT NULL,

        OrderLineId             UNIQUEIDENTIFIER NULL,
        ExternalClaimLineId     NVARCHAR(100)    NULL,

        SourceItemCode          NVARCHAR(100)    NULL,
        ItemCode                NVARCHAR(100)    NULL,
        ColorCode               NVARCHAR(30)     NULL,
        ItemDim1Code            NVARCHAR(30)     NULL,
        BatchCode               NVARCHAR(20)     NULL,
        UsedBarcode             NVARCHAR(100)    NULL,

        Quantity                INT              NOT NULL DEFAULT 1,
        AcceptedQuantity        INT              NOT NULL DEFAULT 0,
        RejectedQuantity        INT              NOT NULL DEFAULT 0,

        ReturnReasonCode        NVARCHAR(10)     NULL,
        SourceReason            NVARCHAR(200)    NULL,
        CustomerNote            NVARCHAR(2000)   NULL,
        StatusCode              TINYINT          NOT NULL DEFAULT 0,

        CreatedIp               NVARCHAR(45)     NULL,
        CreatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        UpdatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsReturnClaimLines_SortOrder UNIQUE (ClaimHeaderId, SortOrder),
        CONSTRAINT FK_WmsReturnClaimLines_OrderLines FOREIGN KEY (OrderLineId) REFERENCES dbo.WmsOrderLines (OrderLineId),
        CONSTRAINT FK_WmsReturnClaimLines_Status FOREIGN KEY (StatusCode) REFERENCES dbo.WmsClaimStatus (StatusCode),
        CONSTRAINT FK_WmsReturnClaimLines_ReturnReasons FOREIGN KEY (CompanyId, ReturnReasonCode) REFERENCES dbo.WmsReturnReasons (CompanyId, ReturnCode),
        CONSTRAINT FK_WmsReturnClaimLines_Items FOREIGN KEY (CompanyId, ItemCode) REFERENCES dbo.WmsItems (CompanyId, ItemCode),
        CONSTRAINT FK_WmsReturnClaimLines_Color FOREIGN KEY (CompanyId, ColorCode) REFERENCES dbo.WmsColor (CompanyId, ColorCode),
        CONSTRAINT FK_WmsReturnClaimLines_ItemDim1 FOREIGN KEY (CompanyId, ItemDim1Code) REFERENCES dbo.WmsItemDim1 (CompanyId, ItemDim1Code),
        CONSTRAINT FK_WmsReturnClaimLines_Batch FOREIGN KEY (CompanyId, BatchCode) REFERENCES dbo.WmsBatch (CompanyId, BatchCode),
        CONSTRAINT FK_WmsReturnClaimLines_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id)
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.WmsReturnClaimLines') AND name = N'IX_WmsReturnClaimLines_Item')
    CREATE INDEX IX_WmsReturnClaimLines_Item ON dbo.WmsReturnClaimLines (CompanyId, ItemCode, ColorCode, ItemDim1Code);
GO

SET NOEXEC OFF;
GO
