/*
    "Gelince haber ver" SMS'i artık sitenin ürün bildirimiyle (webhook) anında gider; zamanlanmış işi ve saat sınırı kaldırıldı.

      dbo.BackgroundJobs   STOREFRONT_STOCK_ALERT satırı silinir (parametre tanımları ve değerleri ON DELETE CASCADE ile
                           birlikte gider). API'nin yeni sürümü bu işi kaydetmez; satır kalırsa Arka Plan Servisleri
                           ekranında çalışmayan bir iş olarak görünür.

    API'den SONRA çalıştırılır: eski sürüm açılırken satırı yeniden ekler. İdempotenttir. Çalıştırma: sqlcmd -f 65001
*/

SET NOCOUNT ON;

IF OBJECT_ID(N'dbo.BackgroundJobs', N'U') IS NOT NULL
    DELETE FROM dbo.BackgroundJobs WHERE Code = N'STOREFRONT_STOCK_ALERT';
GO
