/*
    E-Ticaret SMS bildirim kaydı (dbo.OrderSmsWebhookEvents) artık eklenti katmanındaki kayıtla (dbo.ExtensionWebhookEvents)
    aynı Id'yi taşır; Site Bildirimleri ekranı ikisini bununla birleştirir. Eski kayıtların Id'si, aynı sitenin aynı
    siparişine ait ve en çok 60 saniye önce açılmış bildirimin Id'siyle değiştirilir. OrderSmsWebhookEvents.Id'ye başka
    tablodan başvuru yoktur.

    Bekleyen / yeniden denenecek kayıtlara (StatusCode 1, 4) dokunulmaz: API o sırada işliyor olabilir.
    API yayınından SONRA çalıştırılır (yayından önceki sürüm ayrı Id yazar). İdempotenttir; eşleşmiş kayıt değişmez.
    Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

WITH Pairs AS
(
    SELECT s.Id AS SmsEventId,
           e.Id AS ExtensionEventId,
           ROW_NUMBER() OVER (PARTITION BY s.Id ORDER BY e.CreatedDate DESC, e.Id) AS SmsRank,
           ROW_NUMBER() OVER (PARTITION BY e.Id ORDER BY s.CreatedDate, s.Id) AS ExtensionRank
    FROM dbo.OrderSmsWebhookEvents s
    JOIN dbo.ExtensionWebhookEvents e
      ON e.CompanyExtensionId = s.SourceCompanyExtensionId
     AND e.CompanyId = s.CompanyId
     AND e.ExternalId = s.OrderNumber
     AND s.CreatedDate >= e.CreatedDate
     AND s.CreatedDate < DATEADD(SECOND, 60, e.CreatedDate)
    WHERE s.StatusCode IN (2, 3)
      AND e.StatusCode IN (1, 2)
      AND e.Resource IN (N'order', N'order-created')
      AND NOT EXISTS (SELECT 1 FROM dbo.ExtensionWebhookEvents x WHERE x.Id = s.Id)
      AND NOT EXISTS (SELECT 1 FROM dbo.OrderSmsWebhookEvents x WHERE x.Id = e.Id)
)
UPDATE s
SET Id = p.ExtensionEventId
FROM dbo.OrderSmsWebhookEvents s
JOIN Pairs p ON p.SmsEventId = s.Id
WHERE p.SmsRank = 1 AND p.ExtensionRank = 1;
GO
