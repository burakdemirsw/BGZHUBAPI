/*
    Akıllı Uyarılar: "Sipariş iptal edildi" uyarısı (ORDER_CANCELLED).

      dbo.SmartAlertOrders.CancelledDate  Siparişin iptal edildiğinin fark edildiği an (UTC). Bölünen paket, tamamlanmamış sepet,
                                          silinen sipariş ve kanal ilk okunurken zaten iptal gelen sipariş için boş kalır; iptal geri
                                          alınınca boşalır. Var olan iptal siparişlere yazılmaz (eski iptaller için uyarı açılmasın).

    Ön koşul: 2026-12-14/AddSmartAlerts.sql. İdempotenttir. API açılırken çalışır (gömülü: SmartAlertOrderCancelledDate.Fields.sql,
    AppSchemaInstaller). GO ve süslü ayraç kullanılmaz (EF, script'i biçim metni olarak okur). Dizin
    Infrastructure/SmartAlerts.Persistance/Context/Configurations/SmartAlertConfigurations.cs ile aynıdır.
*/
SET QUOTED_IDENTIFIER ON;
SET XACT_ABORT ON;
SET NOCOUNT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    IF COL_LENGTH(N'dbo.SmartAlertOrders', N'CancelledDate') IS NULL
        EXEC (N'ALTER TABLE dbo.SmartAlertOrders ADD CancelledDate DATETIME2 NULL');

    -- Aynı çalıştırmada eklenen kolon derlemede görünmez; dizin ayrı çalıştırılır. Yalnız iptal edilen siparişleri taşır (küçük kalır).
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_SmartAlertOrders_CompanyId_CancelledDate' AND object_id = OBJECT_ID(N'dbo.SmartAlertOrders'))
        EXEC (N'CREATE INDEX IX_SmartAlertOrders_CompanyId_CancelledDate ON dbo.SmartAlertOrders (CompanyId, CancelledDate)
                WHERE CancelledDate IS NOT NULL');

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;
    THROW;
END CATCH
