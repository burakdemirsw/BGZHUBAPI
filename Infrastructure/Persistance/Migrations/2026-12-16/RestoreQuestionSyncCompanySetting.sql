/*
    Soru senkronu: şirket bazında otomatik çekim parametresini geri açar.

    MARKETPLACE_QUESTION_SYNC.IsCompanySyncEnabled tanımı silinmişti; silinince trendyol / hepsiburada
    question_sync_enabled bağı da (ON DELETE CASCADE) gitti. API açılışta eksik parametreyi geri ekleyemiyordu
    (BackgroundJobService.EnsureRegisteredAsync, düzeltildi), bu yüzden iş bütün şirketleri "kapalı" saydı ve
    soruları yalnız otomatik cevaplama işi (önce soruları çek) çekti.

    Tanım ve bağlar AddBackgroundJobs.sql / AddExtensionSettingCategories.sql'deki değerlerle açılır. Tekrar
    çalıştırılabilir: var olan tanıma ve bağa dokunmaz.
*/
SET NOCOUNT ON;

INSERT INTO dbo.BackgroundJobSettingDefinitions
    (Id, BackgroundJobId, [Key], DisplayName, Description, DataType, InputType, IsRequired, DefaultValue, MinValue, MaxValue, SortOrder, IsActive, CreatedDate, UpdatedDate)
SELECT NEWID(), j.Id, N'IsCompanySyncEnabled', N'Şirket sorularını otomatik çek',
       N'Şirket bazında ezilir: bağlı extension ayarının (Otomasyon → question_sync_enabled) şirket değeri geçerlidir; bu değer, bağı olmayan extension''lar içindir.',
       N'bool', N'switch', 0, N'false', NULL, NULL, 70, 1, SYSUTCDATETIME(), SYSUTCDATETIME()
FROM dbo.BackgroundJobs j
WHERE j.Code = N'MARKETPLACE_QUESTION_SYNC'
  AND NOT EXISTS (SELECT 1 FROM dbo.BackgroundJobSettingDefinitions d WHERE d.BackgroundJobId = j.Id AND d.[Key] = N'IsCompanySyncEnabled');

INSERT INTO dbo.BackgroundJobExtensionSettings (Id, BackgroundJobSettingDefinitionId, ExtensionSettingDefinitionId, CreatedDate, UpdatedDate)
SELECT NEWID(), jd.Id, ed.Id, SYSUTCDATETIME(), SYSUTCDATETIME()
FROM dbo.BackgroundJobSettingDefinitions jd
INNER JOIN dbo.BackgroundJobs j ON j.Id = jd.BackgroundJobId
INNER JOIN dbo.ExtensionSettingDefinitions ed ON ed.[Key] = N'question_sync_enabled'
INNER JOIN dbo.ExtensionDefinitions e ON e.Id = ed.ExtensionId AND e.Code IN (N'trendyol', N'hepsiburada')
WHERE j.Code = N'MARKETPLACE_QUESTION_SYNC' AND jd.[Key] = N'IsCompanySyncEnabled'
  AND NOT EXISTS (SELECT 1 FROM dbo.BackgroundJobExtensionSettings l
                  WHERE l.BackgroundJobSettingDefinitionId = jd.Id AND l.ExtensionSettingDefinitionId = ed.Id);

/* Kontrol */
SELECT j.Code, jd.[Key] AS JobSetting, jd.IsActive, jd.DefaultValue, e.Code AS Extension, ed.[Key] AS ExtensionSetting
FROM dbo.BackgroundJobSettingDefinitions jd
INNER JOIN dbo.BackgroundJobs j ON j.Id = jd.BackgroundJobId
LEFT JOIN dbo.BackgroundJobExtensionSettings l ON l.BackgroundJobSettingDefinitionId = jd.Id
LEFT JOIN dbo.ExtensionSettingDefinitions ed ON ed.Id = l.ExtensionSettingDefinitionId
LEFT JOIN dbo.ExtensionDefinitions e ON e.Id = ed.ExtensionId
WHERE j.Code = N'MARKETPLACE_QUESTION_SYNC' AND jd.[Key] = N'IsCompanySyncEnabled';
