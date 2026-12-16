/*
    "Müşteri soruları otomatik çekilsin" (question_sync_enabled) ayarını trendyol / hepsiburada eklentilerinden kaldırır.

    Soruların çekilmesi Soru & Cevap Merkezi → Ayarlar → Cevaplama'dan yönetilir: "Soruları otomatik cevapla" açık olan
    şirketin soruları otomatik cevaplama işiyle (SyncBeforeAnswer) çekilir. Eklentideki ikinci anahtar kaldırılır.

    Silinenler: şirketlerin kayıtlı değerleri, ayar tanımı ve MARKETPLACE_QUESTION_SYNC.IsCompanySyncEnabled bağı (ON DELETE
    CASCADE). İş parametresinin kendisi kalır (varsayılan false): değeri true yapılırsa bağı kalmayan bütün pazaryerlerinin
    soruları, otomatik cevaplama kapalıyken de çekilir.

    Geri alma: Extension/2026-09-22/AddExtensionSettingCategories.sql tanımı ve bağı yeniden açar. Silinmeden önceki şirket
    değerleri: Esra Helvacı ve Olcay'da trendyol = false, hepsiburada = true.

    Tekrar çalıştırılabilir.
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRANSACTION;

DELETE s
FROM dbo.CompanyExtensionSettings s
INNER JOIN dbo.ExtensionDefinitions e ON e.Id = s.ExtensionId AND e.Code IN (N'trendyol', N'hepsiburada')
WHERE s.[Key] = N'question_sync_enabled';

DELETE ed
FROM dbo.ExtensionSettingDefinitions ed
INNER JOIN dbo.ExtensionDefinitions e ON e.Id = ed.ExtensionId AND e.Code IN (N'trendyol', N'hepsiburada')
WHERE ed.[Key] = N'question_sync_enabled';

UPDATE d
SET d.Description = N'Açılırsa bütün şirketlerin pazaryeri soruları, otomatik cevaplama kapalıyken de düzenli çekilir.',
    d.UpdatedDate = SYSUTCDATETIME()
FROM dbo.BackgroundJobSettingDefinitions d
INNER JOIN dbo.BackgroundJobs j ON j.Id = d.BackgroundJobId AND j.Code = N'MARKETPLACE_QUESTION_SYNC'
WHERE d.[Key] = N'IsCompanySyncEnabled'
  AND d.Description LIKE N'%question[_]sync[_]enabled%';

COMMIT TRANSACTION;

/* Kontrol: üçü de 0 olmalı */
SELECT
    (SELECT COUNT(*) FROM dbo.ExtensionSettingDefinitions WHERE [Key] = N'question_sync_enabled') AS Definitions,
    (SELECT COUNT(*) FROM dbo.CompanyExtensionSettings WHERE [Key] = N'question_sync_enabled') AS CompanyValues,
    (SELECT COUNT(*) FROM dbo.BackgroundJobExtensionSettings l
     INNER JOIN dbo.BackgroundJobSettingDefinitions d ON d.Id = l.BackgroundJobSettingDefinitionId
     WHERE d.[Key] = N'IsCompanySyncEnabled') AS JobLinks;
