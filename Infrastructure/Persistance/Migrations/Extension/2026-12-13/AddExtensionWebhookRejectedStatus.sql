/*
    Eklenti bildirimleri (webhook): reddedilen istekler de kaydedilir.

      dbo.ExtensionWebhookEvents.StatusCode  + 4 reddedildi (adres doğru, sitenin kullanıcı adı / şifresi hatalı).
      IX_ExtensionWebhookEvents_Company_Created  şirketin bildirim listesi (E-Ticaret SMS → Site Bildirimleri).

    API'den önce çalıştırılır (çalıştırılmadan yayınlanan API reddedilen isteği kaydedemez, siteye yine 401 döner).
    Önkoşul: Extension/2026-12-12/AddExtensionWebhooks.sql. İdempotenttir; tekrar çalıştırılabilir.
    Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints
               WHERE name = N'CK_ExtensionWebhookEvents_Status'
                 AND parent_object_id = OBJECT_ID(N'dbo.ExtensionWebhookEvents')
                 AND definition LIKE N'%(4)%')
BEGIN
    BEGIN TRANSACTION;

    IF EXISTS (SELECT 1 FROM sys.check_constraints
               WHERE name = N'CK_ExtensionWebhookEvents_Status' AND parent_object_id = OBJECT_ID(N'dbo.ExtensionWebhookEvents'))
        ALTER TABLE dbo.ExtensionWebhookEvents DROP CONSTRAINT CK_ExtensionWebhookEvents_Status;

    ALTER TABLE dbo.ExtensionWebhookEvents
        ADD CONSTRAINT CK_ExtensionWebhookEvents_Status CHECK (StatusCode IN (1, 2, 3, 4));

    COMMIT TRANSACTION;
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes
               WHERE name = N'IX_ExtensionWebhookEvents_Company_Created' AND object_id = OBJECT_ID(N'dbo.ExtensionWebhookEvents'))
    CREATE INDEX IX_ExtensionWebhookEvents_Company_Created ON dbo.ExtensionWebhookEvents (CompanyId, CreatedDate);
GO
