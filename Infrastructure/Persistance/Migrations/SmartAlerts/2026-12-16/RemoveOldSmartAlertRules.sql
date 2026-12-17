/*
    Akıllı Uyarılar: eski kural yapısından (zamanlanmış kontrol, SMART_ALERT_CHECK) kalanlar silinir. Uyarılar yalnız
    otomasyonlarla (Ticimax'in bildirimi) açılır; eski kuralların kodu 2026-12-15'te kalktı, işin satırı
    2026-12-15/RemoveSmartAlertCheckJob.sql ile silindi.

      dbo.SmartAlerts                  Eski kuralların uyarıları (çok satan tükendi / azaldı, kargoya verme süresi, sipariş
                                       akışı durdu, iade arttı). Otomasyonun açtığı uyarıya dokunulmaz.
      dbo.NotificationInboxItems       Eski kuralların zildeki bildirimleri (/smart-alerts?rule=…; otomasyonunki ?automation=).
      dbo.PushNotificationLogs         Eski kuralların bildirim günlüğü.
      dbo.PushNotificationTypes        Eski kuralların bildirim tipleri: kod tanımlamadığı için Bildirimler bölümünde boşuna
                                       duruyordu. Şirket seçimleri (CompanyPushNotificationSettings) FK ile birlikte silinir.
      dbo.SmartAlertRuleSettings, dbo.SmartAlertRuleValues, dbo.SmartAlertRuleProducts
                                       Eski kural tabloları; kod okumaz, API açılırken de kurulmaz (eski API açılırsa boş
                                       kurar, yeni API açılırken SmartAlertAutomations.Tables.sql kaldırır).

    Elle çalıştırılır. Gömülü değildir. İdempotenttir.
*/
SET QUOTED_IDENTIFIER ON;
SET XACT_ABORT ON;
SET NOCOUNT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    DECLARE @OldRules TABLE (Code NVARCHAR(50) NOT NULL PRIMARY KEY);
    INSERT INTO @OldRules (Code)
    VALUES (N'BEST_SELLER_OUT'), (N'BEST_SELLER_LOW'), (N'SHIP_DEADLINE'), (N'ORDER_FLOW_STOPPED'), (N'RETURN_RATE');

    DELETE FROM dbo.SmartAlerts
    WHERE AutomationId IS NULL AND RuleCode IN (SELECT Code FROM @OldRules);

    DELETE FROM dbo.NotificationInboxItems
    WHERE Url LIKE N'/smart-alerts?rule=%';

    DELETE FROM dbo.PushNotificationLogs
    WHERE TypeCode IN (SELECT N'SA_' + Code FROM @OldRules);

    DELETE FROM dbo.PushNotificationTypes
    WHERE Code IN (SELECT N'SA_' + Code FROM @OldRules);

    IF OBJECT_ID(N'dbo.SmartAlertRuleProducts', N'U') IS NOT NULL
        DROP TABLE dbo.SmartAlertRuleProducts;

    IF OBJECT_ID(N'dbo.SmartAlertRuleValues', N'U') IS NOT NULL
        DROP TABLE dbo.SmartAlertRuleValues;

    IF OBJECT_ID(N'dbo.SmartAlertRuleSettings', N'U') IS NOT NULL
        DROP TABLE dbo.SmartAlertRuleSettings;

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;
    THROW;
END CATCH
