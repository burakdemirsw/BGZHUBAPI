/*
    Ürün ve sipariş aktarımını artık şirket açar (RAFTAKİP → Ayarlar, dbo.WmsSyncStates.IsEnabled). Eylül 2026'daki denemelerden kalan
    sipariş aktarımı satırları açık duruyor; şirket açmadığı hâlde sipariş gelmesin diye kapatılır.

    Firma veritabanlarında çalışır:
      tools/company-db/Update-CompanyDatabases.ps1 -ScriptPath <bu dosya>

    SIRA: yeni API yayınlandıktan sonra, 2_EnableWmsTransferJobs.sql'den ÖNCE.

    İdempotenttir: yalnız 20.12.2026'dan önce çalışmış satırlara bakar; şirketin sonradan açtığı mağazayı kapatmaz (açılan mağazanın son
    çalışması boşalır, sonra yeni tarih alır). Sipariş kaydı silinmez.
*/
SET NOCOUNT ON;
GO

UPDATE dbo.WmsSyncStates
SET IsEnabled = 0,
    UpdatedDate = SYSUTCDATETIME()
WHERE IsEnabled = 1
  AND LastRunDate < '20261220';

PRINT CONCAT(N'Kapatılan eski aktarım satırı: ', @@ROWCOUNT);
GO
