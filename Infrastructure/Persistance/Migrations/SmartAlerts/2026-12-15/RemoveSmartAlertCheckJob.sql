/*
    Akıllı Uyarılar: zamanlanmış kontrol (SMART_ALERT_CHECK) kalktı; uyarılar yalnız sitenin bildirimiyle (webhook) çalışır.
    İşin satırını siler; ayar tanımları ve şirket / eklenti ayarları FK ile (ON DELETE CASCADE) birlikte silinir. Arka Plan
    Servisleri ekranında görünmez olur.

    API yayınlandıktan SONRA elle çalıştırılır (eski API ayaktayken satırı yeniden açar). Gömülü değildir. İdempotenttir.
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;

DELETE FROM dbo.BackgroundJobs WHERE Code = N'SMART_ALERT_CHECK';
