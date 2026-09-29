/*
    WmsReturnClaims / WmsReturnClaimLines: e-ticaret sitesi siparişlerinin iade kaydı.

    WmsClaims pazaryerinden gelen iade talebini taşır; bu belge kendi sitemizdeki (ikas, shopify,
    ticimax, ideasoft) bir siparişin iadesidir: sipariş zorunludur, belge numarası WmsCodeSequences'ten
    üretilir ('RC' → 1-RC-{sıra}), iade edilecek ürünler satırlardadır ve sebep satır bazındadır.

    Sipariş ve ürün WMS'e aktarılmamış olabilir: OrderHeaderId / ItemCode opsiyoneldir, sağlayıcıdaki
    sipariş numarası (OrderNumber) ve stok kodu (SourceItemCode) her zaman yazılır.

    Belge sadeleştirilmiştir: tutar ve depo/yerleştirme alanları taşınmaz — tutar sipariş satırından,
    depo bilgisi iade kabul edildiğinde açılan depo belgesinden okunur.

    Belgeyi müşteri açar: oturum kullanıcısı yoktur, bu yüzden audit kullanıcı kolonları yerine
    isteğin IP'si (CreatedIp) tutulur.

    Önkoşul: AddWmsReturnClaimReasons.sql (dbo.WmsReturnClaimReasons) ve AddWmsAfterReturnClaimActions.sql
    (dbo.WmsAfterReturnClaimActions) çalıştırılmış olmalı.
    Kurulu veritabanı için çalıştırılır (yeni kurulumda CreateWmsDatabase.sql zaten içerir).
    Script tekrar çalıştırılabilir.
*/
USE NebimAI;
GO

SET NOCOUNT ON;
-- Filtreli indeksli tabloda UPDATE icin gereklidir (sqlcmd varsayilani OFF).
SET QUOTED_IDENTIFIER ON;

IF OBJECT_ID(N'dbo.WmsReturnClaimReasons', N'U') IS NULL
BEGIN
    RAISERROR(N'dbo.WmsReturnClaimReasons yok; once AddWmsReturnClaimReasons.sql calistirilmali.', 16, 1);
    SET NOEXEC ON;
END
GO

IF OBJECT_ID(N'dbo.WmsAfterReturnClaimActions', N'U') IS NULL
BEGIN
    RAISERROR(N'dbo.WmsAfterReturnClaimActions yok; once AddWmsAfterReturnClaimActions.sql calistirilmali.', 16, 1);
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
        CargoTrackingNumber     NVARCHAR(100)    NULL,
        ReceivedDate            DATETIME2        NULL,

        Note                    NVARCHAR(2000)   NULL,
        LastSyncedDate          DATETIME2        NOT NULL DEFAULT SYSUTCDATETIME(),
        CreatedIp               NVARCHAR(45)     NULL,
        CreatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        UpdatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsReturnClaims_Number UNIQUE (CompanyId, ClaimNumber),
        CONSTRAINT FK_WmsReturnClaims_Status FOREIGN KEY (StatusCode) REFERENCES dbo.WmsReturnClaimStatus (StatusCode),
        CONSTRAINT FK_WmsReturnClaims_ReturnReasons FOREIGN KEY (CompanyId, ReturnReasonCode) REFERENCES dbo.WmsReturnClaimReasons (CompanyId, ReturnCode),
        CONSTRAINT FK_WmsReturnClaims_AfterReturnActions FOREIGN KEY (CompanyId, AfterReturnActionCode) REFERENCES dbo.WmsAfterReturnClaimActions (CompanyId, ActionCode),
        CONSTRAINT FK_WmsReturnClaims_Extension FOREIGN KEY (ExtensionCode) REFERENCES dbo.ExtensionDefinitions (Code),
        CONSTRAINT FK_WmsReturnClaims_CargoExtension FOREIGN KEY (CargoExtensionId) REFERENCES dbo.ExtensionDefinitions (Id),
        CONSTRAINT FK_WmsReturnClaims_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id)
    );
END
GO

-- Tablo daha önce sipariş belgesine zorunlu bağlı (OrderHeaderId NOT NULL, OrderNumber yok) kurulduysa
-- yükseltilir: iade artık WMS'e aktarılmamış siparişe de açılabilir, bağ sağlayıcı sipariş numarasıyla kurulur.
IF COL_LENGTH(N'dbo.WmsReturnClaims', N'OrderNumber') IS NULL
BEGIN
    ALTER TABLE dbo.WmsReturnClaims ADD OrderNumber NVARCHAR(100) NULL;
END
GO

IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'dbo.WmsReturnClaims') AND name = N'OrderNumber' AND is_nullable = 1)
BEGIN
    -- Mevcut kayıtların numarası varsa sipariş belgesinden, yoksa belge numarasından doldurulur.
    IF COL_LENGTH(N'dbo.WmsReturnClaims', N'OrderHeaderId') IS NOT NULL
        EXEC(N'UPDATE c SET OrderNumber = ISNULL(o.OrderNumber, c.ClaimNumber)
               FROM dbo.WmsReturnClaims c
               LEFT JOIN dbo.WmsOrders o ON o.OrderHeaderId = c.OrderHeaderId
               WHERE c.OrderNumber IS NULL;');
    ELSE
        UPDATE dbo.WmsReturnClaims SET OrderNumber = ClaimNumber WHERE OrderNumber IS NULL;

    -- Kolonun tipi indeks varken değiştirilemez; indeks aşağıda yeniden kurulur.
    IF EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.WmsReturnClaims') AND name = N'IX_WmsReturnClaims_Order')
        DROP INDEX IX_WmsReturnClaims_Order ON dbo.WmsReturnClaims;

    ALTER TABLE dbo.WmsReturnClaims ALTER COLUMN OrderNumber NVARCHAR(100) NOT NULL;
END
GO

-- Eski indeks OrderHeaderId üzerindeydi; artık (CompanyId, OrderNumber) ile aranıyor.
IF EXISTS (SELECT 1 FROM sys.index_columns ic
           JOIN sys.columns col ON col.object_id = ic.object_id AND col.column_id = ic.column_id
           JOIN sys.indexes i ON i.object_id = ic.object_id AND i.index_id = ic.index_id
           WHERE i.object_id = OBJECT_ID(N'dbo.WmsReturnClaims')
             AND i.name = N'IX_WmsReturnClaims_Order' AND col.name = N'OrderHeaderId')
    DROP INDEX IX_WmsReturnClaims_Order ON dbo.WmsReturnClaims;
GO

-- Müşteri kartı, kargo firması kodu ve ek kargo alanları belgede tutulmaz: müşteri siparişten,
-- kargo firması CargoExtensionId'den okunur; takip için yalnızca CargoTrackingNumber kalır.
IF OBJECT_ID(N'dbo.FK_WmsReturnClaims_Customers') IS NOT NULL
    ALTER TABLE dbo.WmsReturnClaims DROP CONSTRAINT FK_WmsReturnClaims_Customers;
GO

IF OBJECT_ID(N'dbo.FK_WmsReturnClaims_DeliveryCompany') IS NOT NULL
    ALTER TABLE dbo.WmsReturnClaims DROP CONSTRAINT FK_WmsReturnClaims_DeliveryCompany;
GO

IF COL_LENGTH(N'dbo.WmsReturnClaims', N'CustomerTypeCode') IS NOT NULL
    ALTER TABLE dbo.WmsReturnClaims DROP COLUMN CustomerTypeCode;
GO

IF COL_LENGTH(N'dbo.WmsReturnClaims', N'CustomerCode') IS NOT NULL
    ALTER TABLE dbo.WmsReturnClaims DROP COLUMN CustomerCode;
GO

IF COL_LENGTH(N'dbo.WmsReturnClaims', N'DeliveryCompanyCode') IS NOT NULL
    ALTER TABLE dbo.WmsReturnClaims DROP COLUMN DeliveryCompanyCode;
GO

IF COL_LENGTH(N'dbo.WmsReturnClaims', N'CargoTrackingLink') IS NOT NULL
    ALTER TABLE dbo.WmsReturnClaims DROP COLUMN CargoTrackingLink;
GO

IF COL_LENGTH(N'dbo.WmsReturnClaims', N'CargoSenderNumber') IS NOT NULL
    ALTER TABLE dbo.WmsReturnClaims DROP COLUMN CargoSenderNumber;
GO

-- Belgeyi müşteri açar ve paketi müşteri gönderir: tabloda kullanıcı kolonu tutulmaz.
IF COL_LENGTH(N'dbo.WmsReturnClaims', N'ReceivedByUserId') IS NOT NULL
BEGIN
    IF OBJECT_ID(N'dbo.FK_WmsReturnClaims_ReceivedByUser') IS NOT NULL
        ALTER TABLE dbo.WmsReturnClaims DROP CONSTRAINT FK_WmsReturnClaims_ReceivedByUser;

    ALTER TABLE dbo.WmsReturnClaims DROP COLUMN ReceivedByUserId;
END
GO

-- Sipariş belgesine bağ tutulmaz: iade sağlayıcıdaki sipariş numarasıyla (OrderNumber) izlenir.
IF COL_LENGTH(N'dbo.WmsReturnClaims', N'OrderHeaderId') IS NOT NULL
BEGIN
    IF OBJECT_ID(N'dbo.FK_WmsReturnClaims_Orders') IS NOT NULL
        ALTER TABLE dbo.WmsReturnClaims DROP CONSTRAINT FK_WmsReturnClaims_Orders;

    IF EXISTS (SELECT 1 FROM sys.index_columns ic
               JOIN sys.columns col ON col.object_id = ic.object_id AND col.column_id = ic.column_id
               JOIN sys.indexes i ON i.object_id = ic.object_id AND i.index_id = ic.index_id
               WHERE i.object_id = OBJECT_ID(N'dbo.WmsReturnClaims')
                 AND i.name = N'IX_WmsReturnClaims_Order' AND col.name = N'OrderHeaderId')
        DROP INDEX IX_WmsReturnClaims_Order ON dbo.WmsReturnClaims;

    ALTER TABLE dbo.WmsReturnClaims DROP COLUMN OrderHeaderId;
END
GO

-- Satırda sağlayıcının stok kodu tutulur; ürün WMS'e aktarılmadıysa ItemCode boş kalabilir.
IF COL_LENGTH(N'dbo.WmsReturnClaimLines', N'SourceItemCode') IS NULL
    ALTER TABLE dbo.WmsReturnClaimLines ADD SourceItemCode NVARCHAR(100) NULL;
GO

IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'dbo.WmsReturnClaimLines') AND name = N'ItemCode' AND is_nullable = 0)
BEGIN
    IF EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.WmsReturnClaimLines') AND name = N'IX_WmsReturnClaimLines_Item')
        DROP INDEX IX_WmsReturnClaimLines_Item ON dbo.WmsReturnClaimLines;

    ALTER TABLE dbo.WmsReturnClaimLines ALTER COLUMN ItemCode NVARCHAR(100) NULL;
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.WmsReturnClaims') AND name = N'IX_WmsReturnClaims_Order')
    CREATE INDEX IX_WmsReturnClaims_Order ON dbo.WmsReturnClaims (CompanyId, OrderNumber);

-- Katalogda olmayan ürünün görseli satırda saklanır (aktarılmış ürünlerde WmsItemImages kullanılır).
IF COL_LENGTH(N'dbo.WmsReturnClaimLines', N'SourceImageUrl') IS NULL
    ALTER TABLE dbo.WmsReturnClaimLines ADD SourceImageUrl NVARCHAR(1000) NULL;
GO

-- Belge numarası sıra kodu 'ReturnClaim' iken 'RC' olarak kısaltıldı: sıra satırı ve açılmış
-- belgelerin numaraları taşınır (1-ReturnClaim-{n} → 1-RC-{n}).
IF EXISTS (SELECT 1 FROM dbo.WmsCodeSequences WHERE SequenceCode = N'ReturnClaim')
BEGIN
    -- Hedef satır zaten varsa sıra numarası büyük olan korunur, eski satır silinir.
    UPDATE t
    SET LastNumber = CASE WHEN s.LastNumber > t.LastNumber THEN s.LastNumber ELSE t.LastNumber END,
        UpdatedDate = GETUTCDATE()
    FROM dbo.WmsCodeSequences t
    JOIN dbo.WmsCodeSequences s ON s.CompanyId = t.CompanyId AND s.SequenceCode = N'ReturnClaim'
    WHERE t.SequenceCode = N'RC';

    DELETE s
    FROM dbo.WmsCodeSequences s
    WHERE s.SequenceCode = N'ReturnClaim'
      AND EXISTS (SELECT 1 FROM dbo.WmsCodeSequences t WHERE t.CompanyId = s.CompanyId AND t.SequenceCode = N'RC');

    UPDATE dbo.WmsCodeSequences
    SET SequenceCode = N'RC', UpdatedDate = GETUTCDATE()
    WHERE SequenceCode = N'ReturnClaim';
END
GO

IF EXISTS (SELECT 1 FROM dbo.WmsReturnClaims WHERE ClaimNumber LIKE N'%-ReturnClaim-%')
    UPDATE dbo.WmsReturnClaims
    SET ClaimNumber = REPLACE(ClaimNumber, N'-ReturnClaim-', N'-RC-'),
        UpdatedDate = GETUTCDATE()
    WHERE ClaimNumber LIKE N'%-ReturnClaim-%';
GO

-- Aynı siparişe iptal edilmemiş ikinci talep açılamaz (servis kontrolünün DB karşılığı; eşzamanlı istekler).
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.WmsReturnClaims') AND name = N'UQ_WmsReturnClaims_OpenOrder')
    CREATE UNIQUE INDEX UQ_WmsReturnClaims_OpenOrder
        ON dbo.WmsReturnClaims (CompanyId, ExtensionCode, OrderNumber)
        WHERE StatusCode <> 9;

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
        SourceImageUrl          NVARCHAR(1000)   NULL,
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
        CONSTRAINT FK_WmsReturnClaimLines_Status FOREIGN KEY (StatusCode) REFERENCES dbo.WmsReturnClaimStatus (StatusCode),
        CONSTRAINT FK_WmsReturnClaimLines_ReturnReasons FOREIGN KEY (CompanyId, ReturnReasonCode) REFERENCES dbo.WmsReturnClaimReasons (CompanyId, ReturnCode),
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
