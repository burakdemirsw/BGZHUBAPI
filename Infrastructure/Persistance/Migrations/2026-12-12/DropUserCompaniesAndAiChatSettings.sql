/*
    Kullanılmayan iki tabloyu kaldırır: UserCompanies, AiChatSettings (yerine AiAppModelSettings). İkisi de boştur.

    !! 1.0.0.25'ten SONRAKİ API sürümü bütün ortamlarda yayınlandıktan sonra çalıştırılır. 1.0.0.25 ve öncesi
       UserCompanies'i kullanıcı silerken okur (tablo yoksa "Kullanıcı Sil" hata verir), AiChatSettings'i de her
       açılışta yeniden oluşturur.

    Tablolardan biri doluysa hiçbir şeyi silmeden hata verir. Tekrar çalıştırılabilir, tek transaction içinde çalışır.
    Çalıştırma: sqlcmd -f 65001.
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    -- Tablo yokken hata vermesin diye varlık kontrolü ayrı IF'tedir
    IF OBJECT_ID(N'dbo.UserCompanies', N'U') IS NOT NULL
    BEGIN
        IF EXISTS (SELECT 1 FROM dbo.UserCompanies)
            THROW 51000, N'UserCompanies boş değil, hiçbir tablo silinmedi.', 1;
    END;

    IF OBJECT_ID(N'dbo.AiChatSettings', N'U') IS NOT NULL
    BEGIN
        IF EXISTS (SELECT 1 FROM dbo.AiChatSettings)
            THROW 51001, N'AiChatSettings boş değil, hiçbir tablo silinmedi.', 1;
    END;

    DROP TABLE IF EXISTS dbo.UserCompanies;
    DROP TABLE IF EXISTS dbo.AiChatSettings;

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
