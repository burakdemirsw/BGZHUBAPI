/*
    E-Ticaret AI Asistanı — sohbette PayTR ile kart ödemesi kaldırıldı; kartla ödeme sitenin kendi ödeme sayfasında yapılır.

      dbo.BackgroundJobs              STOREFRONT_PAYMENT_CHECK satırı silinir (parametre tanımları ve değerleri ON DELETE CASCADE ile
                                      birlikte gider). API'nin yeni sürümü bu işi kaydetmez.
      dbo.StorefrontPaymentAccounts   mağazaların PayTR anahtarları silinir (tablo kaldırılır); artık hiçbir yerde okunmaz.

    Durur: dbo.StorefrontPayments (eski siparişlerin ödemesi Siparişler ekranında görünür) ve "Kredi / Banka Kartı" yöntemi
    (card_online). Aboneliklerin PayTR ayarıyla (dbo.PayTrSettings) ilgisi yoktur.

    API'den SONRA çalıştırılır: eski sürüm tabloyu okur, açılırken iş satırını yeniden ekler. Önce ödemesi bekleyen kayıt (StatusCode = 1)
    kalmadığına bakılır. İdempotenttir. Çalıştırma: sqlcmd -f 65001
*/

SET NOCOUNT ON;

IF OBJECT_ID(N'dbo.BackgroundJobs', N'U') IS NOT NULL
    DELETE FROM dbo.BackgroundJobs WHERE Code = N'STOREFRONT_PAYMENT_CHECK';
GO

IF OBJECT_ID(N'dbo.StorefrontPaymentAccounts', N'U') IS NOT NULL
    DROP TABLE dbo.StorefrontPaymentAccounts;
GO
