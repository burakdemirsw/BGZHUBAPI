/*
    Pazaryeri soruları otomatik cevaplama kapalıyken de çekilsin: MARKETPLACE_QUESTION_SYNC.IsCompanySyncEnabled = true.

    RemoveQuestionSyncExtensionSetting.sql ile eklenti bağı kalktığından bu değer bütün şirketlere uygulanır. Soru & Cevap
    lisansı biten şirket ve şirkette kapalı olan eklenti taranmaz. Arka Plan Servisleri'nden değiştirilmiş bir değer varsa
    (dbo.BackgroundJobSettings) o geçerli kalır.

    Önkoşul: RemoveQuestionSyncExtensionSetting.sql. Tekrar çalıştırılabilir.
*/
SET NOCOUNT ON;

UPDATE d
SET d.DefaultValue = N'true',
    d.Description = N'Açıksa bütün şirketlerin pazaryeri soruları düzenli çekilir. Kapatılırsa yalnız otomatik cevaplaması açık şirketlerin soruları çekilir.',
    d.UpdatedDate = SYSUTCDATETIME()
FROM dbo.BackgroundJobSettingDefinitions d
INNER JOIN dbo.BackgroundJobs j ON j.Id = d.BackgroundJobId AND j.Code = N'MARKETPLACE_QUESTION_SYNC'
WHERE d.[Key] = N'IsCompanySyncEnabled'
  AND d.DefaultValue <> N'true';

/* Kontrol */
SELECT j.Code, j.IsEnabled, d.[Key], d.IsActive, d.DefaultValue, s.[Value]
FROM dbo.BackgroundJobSettingDefinitions d
INNER JOIN dbo.BackgroundJobs j ON j.Id = d.BackgroundJobId
LEFT JOIN dbo.BackgroundJobSettings s ON s.SettingDefinitionId = d.Id
WHERE j.Code = N'MARKETPLACE_QUESTION_SYNC' AND d.[Key] = N'IsCompanySyncEnabled';
