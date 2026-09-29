/*
    WmsReturnClaimCargos: iade talebi ↔ kargo firması çapraz tablosu.

    Müşteri iade talebini açtıktan sonra paketi göndereceği kargo firmasında gönderi açılır
    (DHL, Aras, Yurtiçi, Sürat, Hepsijet — Extension.Application ICargoSenderService üzerinden).
    Bu tablo talep ile açılan gönderinin bilgilerini tutar: hangi firma, hangi belge/sipariş numarası,
    hangi entegrasyon kodu, hangi takip numarası, paket hangi depoya gelecek.

    Kurallar:
      - Kargo firması adı burada tekrar edilmez; CargoExtensionId → dbo.ExtensionDefinitions (Id).
      - Gönderici tarafı belgede tekrar edilmez; kargo firmasına şirketin müşteri numarası
        (dbo.WmsReturnClaimCargoCompanies.CustomerNo) gider, depo/adres bilgisi taşınmaz.
      - Gönderinin ham istek/cevabı (ZPL etiket dahil) dbo.CargoLogs'tadır.
      - Gönderiyi müşteri açtırır: audit kullanıcı kolonu yoktur, isteğin IP'si (CreatedIp) tutulur.
      - Bir talebin aynı anda tek açık gönderisi olabilir (UQ_WmsReturnClaimCargos_OpenClaim);
        iptal edilen gönderiden sonra yenisi açılabilir.

    Önkoşul: AddWmsReturnClaims.sql (dbo.WmsReturnClaims) çalıştırılmış ve
    dbo.ExtensionDefinitions dolu olmalı.
    Kurulu veritabanı için çalıştırılır (yeni kurulumda CreateWmsDatabase.sql zaten içerir).
    Script tekrar çalıştırılabilir.
*/
USE NebimAI;
GO

SET NOCOUNT ON;
-- Filtreli indeksli tabloda yazma icin gereklidir (sqlcmd varsayilani OFF).
SET QUOTED_IDENTIFIER ON;
GO

IF OBJECT_ID(N'dbo.WmsReturnClaims', N'U') IS NULL
BEGIN
    RAISERROR(N'dbo.WmsReturnClaims yok; once AddWmsReturnClaims.sql calistirilmali.', 16, 1);
    SET NOEXEC ON;
END
GO

IF OBJECT_ID(N'dbo.WmsReturnClaimCargos', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsReturnClaimCargos
    (
        Id                      UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsReturnClaimCargos PRIMARY KEY DEFAULT NEWID(),
        CompanyId               UNIQUEIDENTIFIER NOT NULL,
        ReturnClaimId           UNIQUEIDENTIFIER NOT NULL,  -- iade talebi: dbo.WmsReturnClaims (Id)
        ClaimNumber             NVARCHAR(30)     NOT NULL,  -- gönderinin açıldığı iade belge numarası (1-RC-{sıra})
        OrderNumber             NVARCHAR(100)    NOT NULL,  -- sağlayıcıdaki sipariş numarası
        CargoExtensionId        UNIQUEIDENTIFIER NOT NULL,  -- kargo firması: dbo.ExtensionDefinitions (Id)
        ReferenceNumber         NVARCHAR(50)     NOT NULL,  -- kargo firmasına giden entegrasyon kodu (iptal de bununla yapılır)
        TrackingNumber          NVARCHAR(100)    NULL,
        TrackingUrl             NVARCHAR(500)    NULL,
        PaymentType             TINYINT          NOT NULL DEFAULT 2,  -- 1 gönderici, 2 alıcı öder (iadede paketi şirket öder)
        PieceCount              INT              NOT NULL DEFAULT 1,
        Desi                    INT              NOT NULL DEFAULT 0,
        Kg                      INT              NOT NULL DEFAULT 0,
        IsCancelled             BIT              NOT NULL DEFAULT 0,
        CancelledDate           DATETIME2        NULL,
        CreatedIp               NVARCHAR(45)     NULL,
        CreatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        UpdatedDate             DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsReturnClaimCargos_Reference UNIQUE (CompanyId, ReferenceNumber),
        CONSTRAINT FK_WmsReturnClaimCargos_Claims FOREIGN KEY (ReturnClaimId) REFERENCES dbo.WmsReturnClaims (Id) ON DELETE CASCADE,
        CONSTRAINT FK_WmsReturnClaimCargos_Extension FOREIGN KEY (CargoExtensionId) REFERENCES dbo.ExtensionDefinitions (Id),
        CONSTRAINT FK_WmsReturnClaimCargos_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id)
    );
END
GO

-- Bir talebin aynı anda tek açık gönderisi olur; iptal edilenden sonra yenisi açılabilir.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.WmsReturnClaimCargos') AND name = N'UQ_WmsReturnClaimCargos_OpenClaim')
    CREATE UNIQUE INDEX UQ_WmsReturnClaimCargos_OpenClaim
        ON dbo.WmsReturnClaimCargos (ReturnClaimId)
        WHERE IsCancelled = 0;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.WmsReturnClaimCargos') AND name = N'IX_WmsReturnClaimCargos_Order')
    CREATE INDEX IX_WmsReturnClaimCargos_Order ON dbo.WmsReturnClaimCargos (CompanyId, OrderNumber);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.WmsReturnClaimCargos') AND name = N'IX_WmsReturnClaimCargos_Tracking')
    CREATE INDEX IX_WmsReturnClaimCargos_Tracking ON dbo.WmsReturnClaimCargos (CompanyId, TrackingNumber);
GO

SET NOEXEC OFF;
GO
