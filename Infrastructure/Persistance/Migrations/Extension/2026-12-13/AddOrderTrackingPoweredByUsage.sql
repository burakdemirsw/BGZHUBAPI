/*
    Sipariş Takip & İade — kullanım verileri: sayfanın altındaki "Powered by bogazicisoft.com" bağlantısına tıklama.

      dbo.OrderTrackingUsageEvents   CK_OrderTrackingUsageEvents_EventType: powered_by eklenir.

    Önkoşul: AddOrderTrackingUsageEvents.sql. API'den önce çalıştırılır; eski API'yi etkilemez.
    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints
               WHERE parent_object_id = OBJECT_ID(N'dbo.OrderTrackingUsageEvents') AND name = N'CK_OrderTrackingUsageEvents_EventType' AND definition LIKE N'%powered[_]by%')
BEGIN
    BEGIN TRANSACTION;
    ALTER TABLE dbo.OrderTrackingUsageEvents DROP CONSTRAINT IF EXISTS CK_OrderTrackingUsageEvents_EventType;
    ALTER TABLE dbo.OrderTrackingUsageEvents ADD CONSTRAINT CK_OrderTrackingUsageEvents_EventType
        CHECK (EventType IN (N'page_open', N'order_found', N'code_sent', N'order_view', N'cargo_track', N'invoice_view', N'return_start', N'return_created', N'powered_by'));
    COMMIT TRANSACTION;
END
GO
