/*
    Sipariş Takip & İade — kullanım verileri (müşterinin sipariş takip sayfasında yaptıkları).

      dbo.OrderTrackingUsageEvents   her işlem bir satır. EventType: page_open (sayfayı açtı), order_found (siparişini
                                     sorguladı), code_sent (doğrulama kodu istedi), order_view (sipariş detayını gördü),
                                     cargo_track (kargo takibine gitti), invoice_view (faturayı açtı),
                                     return_start (iade talebine başladı), return_created (iade talebi oluşturdu).
                                     Source: panel (sitedeki müşteri paneli), link (gönderilen sipariş bağlantısı).
                                     VisitorId tarayıcıda üretilen rastgele değerdir; ad, telefon, IP ve sipariş
                                     numarası tutulmaz.

    "Powered by" bağlantısının tıklamaları (powered_by) AddOrderTrackingPoweredByUsage.sql ile eklenir.

    API'den önce çalıştırılır. İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF OBJECT_ID(N'dbo.OrderTrackingUsageEvents', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.OrderTrackingUsageEvents
    (
        Id          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_OrderTrackingUsageEvents PRIMARY KEY DEFAULT NEWID(),
        CompanyId   UNIQUEIDENTIFIER NOT NULL,
        ExtensionId UNIQUEIDENTIFIER NOT NULL,
        VisitorId   UNIQUEIDENTIFIER NOT NULL,
        EventType   NVARCHAR(20)     NOT NULL,
        Source      NVARCHAR(20)     NOT NULL,
        CreatedDate DATETIME2        NOT NULL CONSTRAINT DF_OrderTrackingUsageEvents_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate DATETIME2        NOT NULL CONSTRAINT DF_OrderTrackingUsageEvents_UpdatedDate DEFAULT SYSUTCDATETIME(),
        CONSTRAINT CK_OrderTrackingUsageEvents_EventType CHECK (EventType IN (N'page_open', N'order_found', N'code_sent', N'order_view', N'cargo_track', N'invoice_view', N'return_start', N'return_created')),
        CONSTRAINT CK_OrderTrackingUsageEvents_Source CHECK (Source IN (N'panel', N'link'))
    );
END
GO

-- Panel raporu: şirketin son günlerdeki işlemleri.
IF NOT EXISTS (SELECT 1 FROM sys.indexes
               WHERE object_id = OBJECT_ID(N'dbo.OrderTrackingUsageEvents') AND name = N'idx_OrderTrackingUsageEvents_Company')
    CREATE INDEX idx_OrderTrackingUsageEvents_Company ON dbo.OrderTrackingUsageEvents (CompanyId, CreatedDate)
        INCLUDE (VisitorId, EventType, Source);
GO
