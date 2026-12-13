/*
    Sipariş Takip & İade — kullanım verileri: sayfanın açıldığı site.

      dbo.OrderTrackingUsageEvents.ReferrerHost   sayfanın açıldığı sitenin alan adı (www.magaza.com). Adresin devamı
                                                  tutulmaz; doğrudan açıldıysa boş.

    Önkoşul: AddOrderTrackingUsageEvents.sql. API'den önce çalıştırılır (eski API kolonla da çalışır).
    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF COL_LENGTH(N'dbo.OrderTrackingUsageEvents', N'ReferrerHost') IS NULL
    ALTER TABLE dbo.OrderTrackingUsageEvents ADD ReferrerHost NVARCHAR(253) NULL;
GO
