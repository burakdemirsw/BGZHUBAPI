/*
    WmsOrderShipments: siparişin iade talebinden bağımsız kargo gönderileri.

    Personel bir pazaryeri / site siparişini (sağlayıcı + sipariş numarası) doğrudan kargo firmasına
    bildirir (DHL, Aras, Yurtiçi, Sürat, Hepsijet — Extension.Application ICargoSenderService üzerinden).
    Bu tablo açılan gönderinin bilgilerini tutar: hangi firma, hangi kargo numarası (firmaya giden
    referans kodu), firmanın ayrıca verdiği takip numarası ve kapıda ödeme tutarı.

    Kurallar:
      - İade talebine bağ yoktur; iade gönderileri dbo.WmsReturnClaimCargos'tadır.
      - Sipariş belgesine FK verilmez: sipariş sağlayıcıdaki numarasıyla izlenir (ExtensionCode + OrderNumber).
      - Bir siparişe birden çok gönderi açılabilir (ayrı koliler, yeniden gönderim); sipariş başına tekillik yoktur.
      - Kargo numarası (ReferenceNumber) iade serisinden değil, dbo.WmsOrderShipmentReferenceNumbers
        üretecinden (3.000.000.000'lı seri) alınır.
      - Kapıda ödeme tutarı yalnızca siparişin iptal edilmemiş ilk kapıda ödemeli gönderisine yazılır;
        aynı tutar ikinci kez tahsil edilmesin diye sonraki gönderiler kapıda ödemesiz açılır.
      - Kargo firması adı tekrar edilmez; CargoExtensionId → dbo.ExtensionDefinitions (Id). Firma,
        şirketin kargo tanımından (dbo.WmsReturnClaimCargoCompanies) seçilir.
      - Alıcı adresi belgede tekrar edilmez (sağlayıcıdan okunur); gönderinin ham istek/cevabı ve
        ZPL etiketi dbo.CargoShipments'tadır.
      - Gönderiyi personel açar: audit kullanıcı kolonları zorunludur.

    Önkoşul: dbo.ExtensionDefinitions, dbo.Companies ve dbo.Users dolu olmalı.
    Kurulu veritabanı için çalıştırılır. Script tekrar çalıştırılabilir.
*/
USE BgzHub;
GO

SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON;
GO

IF OBJECT_ID(N'dbo.WmsOrderShipments', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsOrderShipments
    (
        Id                      UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsOrderShipments PRIMARY KEY DEFAULT NEWID(),
        CompanyId               UNIQUEIDENTIFIER NOT NULL,
        ExtensionCode           NVARCHAR(50)     NOT NULL,  -- siparişin sağlayıcısı: dbo.ExtensionDefinitions (Code) — ticimax ...
        OrderNumber             NVARCHAR(100)    NOT NULL,  -- sağlayıcıdaki sipariş numarası
        CargoExtensionId        UNIQUEIDENTIFIER NOT NULL,  -- kargo firması: dbo.ExtensionDefinitions (Id)
        ReferenceNumber         NVARCHAR(50)     NOT NULL,  -- kargo firmasına giden entegrasyon kodu (iptal ve sorgu bununla yapılır)
        TrackingNumber          NVARCHAR(100)    NULL,      -- firmanın verdiği takip numarası (DHL'de açılışta boş döner)
        TrackingUrl             NVARCHAR(500)    NULL,
        PaymentType             TINYINT          NOT NULL DEFAULT 1,  -- 1 gönderici, 2 alıcı öder
        IsCashOnDelivery        BIT              NOT NULL DEFAULT 0,
        CodAmount               DECIMAL(18, 2)   NOT NULL DEFAULT 0,  -- kapıda tahsil edilecek tutar; kapıda ödemesizde 0
        PieceCount              INT              NOT NULL DEFAULT 1,
        Desi                    INT              NOT NULL DEFAULT 0,
        Kg                      INT              NOT NULL DEFAULT 0,
        IsCancelled             BIT              NOT NULL DEFAULT 0,
        CancelledDate           DATETIME2        NULL,
        CreatedIp               NVARCHAR(45)     NULL,
        CreatedUserId           UNIQUEIDENTIFIER NOT NULL,
        CreatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId       UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsOrderShipments_Reference UNIQUE (CompanyId, ReferenceNumber),
        CONSTRAINT FK_WmsOrderShipments_Extension FOREIGN KEY (CargoExtensionId) REFERENCES dbo.ExtensionDefinitions (Id),
        CONSTRAINT FK_WmsOrderShipments_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsOrderShipments_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsOrderShipments_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO

/*
    dbo.WmsOrderShipmentReferenceNumbers: sipariş gönderilerinin kargo numarası üreteci.

    İade gönderileri dbo.CargoReferenceNumbers (2.000.000.000'dan başlayan seri) kullanır; sipariş
    gönderileri ayırt edilebilsin diye kendi serisinden numara alır: 3.000.000.000 - 3.999.999.999
    (her zaman 10 hane, döngü yok). İki seri aynı kargo hesabına gittiği için aralıklar çakışmaz.
    Transaction geri alınsa bile numara geri dönmez; firmaya gitmiş bir numara ikinci kez üretilmez.
*/
IF NOT EXISTS (SELECT 1 FROM sys.sequences WHERE object_id = OBJECT_ID(N'dbo.WmsOrderShipmentReferenceNumbers'))
    CREATE SEQUENCE dbo.WmsOrderShipmentReferenceNumbers
        AS BIGINT
        START WITH 3000000000
        INCREMENT BY 1
        MINVALUE 3000000000
        MAXVALUE 3999999999
        NO CYCLE
        CACHE 50;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.WmsOrderShipments') AND name = N'IX_WmsOrderShipments_Order')
    CREATE INDEX IX_WmsOrderShipments_Order ON dbo.WmsOrderShipments (CompanyId, ExtensionCode, OrderNumber);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.WmsOrderShipments') AND name = N'IX_WmsOrderShipments_Tracking')
    CREATE INDEX IX_WmsOrderShipments_Tracking ON dbo.WmsOrderShipments (CompanyId, TrackingNumber);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.WmsOrderShipments') AND name = N'IX_WmsOrderShipments_CreatedDate')
    CREATE INDEX IX_WmsOrderShipments_CreatedDate ON dbo.WmsOrderShipments (CompanyId, CreatedDate DESC);
GO
