/*
    Ücretli lisansla AI kredisi gelmez, kredi ayrı satılır (kullanıcı kararı, 2026-12-16). Yalnız deneme lisansı kredisiyle gelir.

    1. Ücretli lisanstan dönem kredisi alan cüzdanlarda bu dönemin harcanmayan kredisi biriken krediye (LoadedUsd) aktarılır
       ve AiCreditTransactions'a MANUAL hareket yazılır; dönem kredisi 0 olur. AI durmaz, bundan sonra lisansla kredi gelmez.
       Süren ya da yakında biten deneme lisansı olan şirketin cüzdanına dokunulmaz (deneme kredisi kalır).
    2. Ücretli lisansların MonthlyAiCreditUsd'si ve IsAiCreditUnlimited'i 0 yapılır.

    İkisi tek işlemdedir: arada çalışan API (eski sürüm) dönem kredisini aktarmadan sıfırlamasın. API yayınından önce ya da
    sonra çalıştırılabilir. İdempotenttir: ikinci çalıştırmada aktarılacak dönem kredisi kalmaz. Çalıştırma: sqlcmd -f 65001
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON; -- AiCreditTransactions'taki süzgeçli index ister (sqlcmd varsayılanı kapalı)

DECLARE @now DATETIME2 = SYSDATETIME();
DECLARE @moved TABLE (CompanyId UNIQUEIDENTIFIER NOT NULL, CreditUsd DECIMAL(18, 8) NOT NULL);

BEGIN TRANSACTION;

UPDATE dbo.Plans
SET MonthlyAiCreditUsd = 0, IsAiCreditUnlimited = 0, UpdatedDate = @now
WHERE IsTrial = 0 AND (MonthlyAiCreditUsd <> 0 OR IsAiCreditUnlimited = 1);

UPDATE w
SET LoadedUsd = w.LoadedUsd + CASE WHEN w.PeriodUsedUsd < w.PeriodAllowanceUsd THEN w.PeriodAllowanceUsd - w.PeriodUsedUsd ELSE 0 END,
    -- "Kredi azaldı" uyarısı aktarılan krediye göre hesaplansın
    LastLoadUsd = CASE WHEN w.PeriodAllowanceUsd - w.PeriodUsedUsd > w.LastLoadUsd THEN w.PeriodAllowanceUsd - w.PeriodUsedUsd ELSE w.LastLoadUsd END,
    PeriodAllowanceUsd = 0,
    AlertLevel = CASE WHEN w.PeriodUsedUsd < w.PeriodAllowanceUsd THEN 0 ELSE w.AlertLevel END,
    UpdatedDate = @now
OUTPUT inserted.CompanyId, inserted.LoadedUsd - deleted.LoadedUsd INTO @moved (CompanyId, CreditUsd)
FROM dbo.AiCreditWallets w WITH (UPDLOCK, HOLDLOCK)
WHERE w.PeriodAllowanceUsd > 0
  AND NOT EXISTS (
      SELECT 1
      FROM dbo.Subscriptions s
      JOIN dbo.Plans p ON p.Id = s.PlanId
      WHERE s.CompanyId = w.CompanyId AND p.IsTrial = 1 AND s.IsActive = 1 AND s.IsCancelled = 0
        AND s.EndDate > DATEADD(DAY, -30, @now));

INSERT INTO dbo.AiCreditTransactions (Id, CompanyId, TypeCode, CreditUsd, PaymentId, Note, UserId, CreatedDate)
SELECT NEWID(), CompanyId, N'MANUAL', CreditUsd, NULL,
       N'Lisansla gelen AI kredisi kaldırıldı; bu dönemin harcanmayan kredisi biriken krediye aktarıldı.', NULL, @now
FROM @moved
WHERE CreditUsd > 0;

COMMIT TRANSACTION;

SELECT c.Name AS Company, m.CreditUsd AS MovedUsd
FROM @moved m
LEFT JOIN dbo.Companies c ON c.Id = m.CompanyId
ORDER BY c.Name;
