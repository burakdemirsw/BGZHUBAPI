/*
    Deneme lisansıyla da AI kredisi gelmez: lisans (deneme dahil) kredi vermez, kredi ayrı satılır (kullanıcı kararı,
    2026-12-16). RemoveLicenceAiCredits.sql'den sonra çalışır.

    1. Lisansların MonthlyAiCreditUsd'si 0 yapılır (ücretlilerde zaten 0; kalan yalnız denemedir).
    2. Denemeyle gelmiş, harcanmamış dönem kredisi silinir (PeriodAllowanceUsd = 0). Biriken krediye aktarılmaz; yüklenen /
       biriken krediye (LoadedUsd) dokunulmaz.

    İkisi tek işlemdedir: arada çalışan API, lisansın kredisi düşünce dönem kredisini biriken krediye aktarmasın.
    İdempotenttir. Çalıştırma: sqlcmd -f 65001
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON;

DECLARE @now DATETIME2 = SYSDATETIME();
DECLARE @removed TABLE (CompanyId UNIQUEIDENTIFIER NOT NULL, RemovedUsd DECIMAL(18, 8) NOT NULL);

BEGIN TRANSACTION;

UPDATE dbo.AiCreditWallets WITH (UPDLOCK, HOLDLOCK)
SET PeriodAllowanceUsd = 0, UpdatedDate = @now
OUTPUT inserted.CompanyId, CASE WHEN deleted.PeriodUsedUsd < deleted.PeriodAllowanceUsd
                                THEN deleted.PeriodAllowanceUsd - deleted.PeriodUsedUsd ELSE 0 END INTO @removed (CompanyId, RemovedUsd)
WHERE PeriodAllowanceUsd > 0;

UPDATE dbo.Plans
SET MonthlyAiCreditUsd = 0, UpdatedDate = @now
WHERE MonthlyAiCreditUsd <> 0;

COMMIT TRANSACTION;

SELECT c.Name AS Company, r.RemovedUsd
FROM @removed r
LEFT JOIN dbo.Companies c ON c.Id = r.CompanyId
ORDER BY c.Name;
