/*
    AI maliyet düzeltmeleri (2026-12-18). API'den SONRA çalıştırılır: eski API dönem kolonlarına yazar ve model adını önekli loglar.

    1. AI kredisinde dönem kalmadı (lisansla kredi gelmez, kredi tek bakiyedir): AiCreditWallets'tan PeriodSubscriptionId,
       PeriodStart, PeriodEnd, PeriodAllowanceUsd kolonları kaldırılır. Kaldırmadan önce dönem kredisi kalan cüzdan olmadığı
       denetlenir (2026-12-16'dan beri hepsi 0 / boş); varsa betik durur. PeriodUsedUsd kalır: artık son yüklemeden bu yana
       harcanandır.
    2. Lisansı olmayan ve kredi yüklenmemiş şirkette AI ücretsiz çalışmasın: AiCreditSettings.AllowWithoutPlan = 0. Kredi
       Ayarları'ndan yeniden açılabilir.
    3. AiRequestLogs.Model'deki sağlayıcı öneki kaldırılır ("anthropic:", "openai:", "Open AI:"); yeni kayıtlar öneksiz yazılır,
       raporlar model adına göre gruplanır.
    4. Kaynağı yazılmamış 7 eski Soru & Cevap isteğinin (2026-12-11, istemlerinden anlaşıldı) kaynağı yazılır.

    Tek işlemdedir, idempotenttir. Çalıştırma: sqlcmd -f 65001
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;

BEGIN TRANSACTION;

IF COL_LENGTH('dbo.AiCreditWallets', 'PeriodAllowanceUsd') IS NOT NULL
BEGIN
    -- Kolon kalkınca ikinci çalıştırma derlenebilsin diye dinamik
    DECLARE @withAllowance INT;
    EXEC sp_executesql N'SELECT @n = COUNT(*) FROM dbo.AiCreditWallets WHERE PeriodAllowanceUsd > 0', N'@n INT OUTPUT', @n = @withAllowance OUTPUT;
    IF @withAllowance > 0
        THROW 50001, N'Dönem kredisi kalan cüzdan var; önce biriken krediye aktarılmalı (2026-12-16/RemoveLicenceAiCredits.sql).', 1;

    ALTER TABLE dbo.AiCreditWallets DROP COLUMN PeriodAllowanceUsd;
END;

IF COL_LENGTH('dbo.AiCreditWallets', 'PeriodSubscriptionId') IS NOT NULL
    ALTER TABLE dbo.AiCreditWallets DROP COLUMN PeriodSubscriptionId;
IF COL_LENGTH('dbo.AiCreditWallets', 'PeriodStart') IS NOT NULL
    ALTER TABLE dbo.AiCreditWallets DROP COLUMN PeriodStart;
IF COL_LENGTH('dbo.AiCreditWallets', 'PeriodEnd') IS NOT NULL
    ALTER TABLE dbo.AiCreditWallets DROP COLUMN PeriodEnd;

UPDATE dbo.AiCreditSettings
SET AllowWithoutPlan = 0, UpdatedDate = SYSDATETIME()
WHERE AllowWithoutPlan = 1;

UPDATE dbo.AiRequestLogs
SET Model = LTRIM(SUBSTRING(Model, CHARINDEX(N':', Model) + 1, 200))
WHERE Model LIKE N'anthropic:%' OR Model LIKE N'openai:%' OR Model LIKE N'Open AI:%';

UPDATE dbo.AiRequestLogs
SET Source = N'mq-auto-answer'
WHERE Source IS NULL
  AND Id IN ('e4393149-0be1-466a-ba03-ba2ac49acc63', '326be445-43cc-4113-9b80-48680790d094', '471e9889-42e1-4154-87d9-cc17ab9630a6',
             'ec3ea602-4bdb-4a37-9fab-b0608b1c9d1f', 'a5f7be54-d097-457f-b9a2-5ad875831bb8');

UPDATE dbo.AiRequestLogs
SET Source = N'mq-knowledge'
WHERE Source IS NULL
  AND Id IN ('f132c1d8-f688-4822-a9d8-cb538ce8eee5', '2b67205f-5d67-498d-a9c4-6456fae36638');

COMMIT TRANSACTION;

SELECT
    (SELECT COUNT(*) FROM sys.columns WHERE object_id = OBJECT_ID('dbo.AiCreditWallets') AND name LIKE N'Period%') AS WalletPeriodColumns, -- 1 (PeriodUsedUsd)
    (SELECT TOP (1) AllowWithoutPlan FROM dbo.AiCreditSettings) AS AllowWithoutPlan,
    (SELECT COUNT(*) FROM dbo.AiRequestLogs WHERE Model LIKE N'anthropic:%' OR Model LIKE N'openai:%' OR Model LIKE N'Open AI:%') AS PrefixedModels,
    (SELECT COUNT(*) FROM dbo.AiRequestLogs WHERE Source IS NULL AND CreatedDate >= '2026-12-01') AS LogsWithoutSource;
