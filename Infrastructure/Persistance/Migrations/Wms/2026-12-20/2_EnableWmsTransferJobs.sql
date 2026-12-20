/*
    WMS ürün ve sipariş aktarımını çalıştıran iki arka plan işini açar. İşler yalnız şirketin RAFTAKİP → Ayarlar'da açtığı mağazaları
    tarar; hiçbir şirket açmadıysa bir şey aktarmaz.
      - WMS_ITEM_SYNC, WMS_ORDER_SYNC: IsEnabled = 1, açıklamaları yeni davranışa göre.
      - WMS_ITEM_SYNC / InitialLookbackDays parametresi kalkar: ilk açılışta geriye dönük gün değil, bütün ürünler gelir.

    Yalnız ana veritabanında (BgzHub) çalışır.

    SIRA: YENİ API CANLIYA ALINDIKTAN ve 1_CloseOldOrderTransfers.sql firma veritabanlarına basıldıktan SONRA. Eski API satırı olmayan
    mağazayı açık sayar: önce çalışırsa bütün mağazaların aktarımı kendiliğinden başlar.

    İdempotenttir. İş sonradan elle kapatıldıysa yeniden çalıştırmak onu açar.
*/
USE BgzHub;
GO
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

DECLARE @now DATETIME2 = SYSUTCDATETIME();

UPDATE j
SET j.IsEnabled = 1,
    j.Description = x.Description,
    j.UpdatedDate = @now
FROM dbo.BackgroundJobs j
JOIN (VALUES
    (N'WMS_ITEM_SYNC',  N'Şirketin RAFTAKİP → Ayarlar''da açtığı e-ticaret sitelerinden (Ticimax, ikas, Shopify) ürün kartlarını WMS kataloğuna aktarır (takip: WmsSyncStates).'),
    (N'WMS_ORDER_SYNC', N'Şirketin RAFTAKİP → Ayarlar''da açtığı pazaryeri ve sitelerden siparişleri WMS''e aktarır (takip: WmsSyncStates).')
) x (Code, Description) ON x.Code = j.Code;

IF @@ROWCOUNT <> 2
    THROW 50000, N'WMS_ITEM_SYNC / WMS_ORDER_SYNC işleri bulunamadı: yeni API bir kez çalışmış olmalı.', 1;

-- Değeri de (dbo.BackgroundJobSettings) birlikte silinir: FK ON DELETE CASCADE.
DELETE d
FROM dbo.BackgroundJobSettingDefinitions d
JOIN dbo.BackgroundJobs j ON j.Id = d.BackgroundJobId
WHERE j.Code = N'WMS_ITEM_SYNC' AND d.[Key] = N'InitialLookbackDays';

COMMIT TRANSACTION;
GO

SELECT j.Code, j.IsEnabled, j.IntervalSeconds, j.NextRunDate,
       (SELECT STRING_AGG(d.[Key], N', ') FROM dbo.BackgroundJobSettingDefinitions d WHERE d.BackgroundJobId = j.Id) AS SettingKeys
FROM dbo.BackgroundJobs j
WHERE j.Code IN (N'WMS_ITEM_SYNC', N'WMS_ORDER_SYNC');
GO
