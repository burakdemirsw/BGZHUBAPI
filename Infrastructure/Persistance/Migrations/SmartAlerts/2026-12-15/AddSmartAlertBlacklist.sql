/*
    Akıllı Uyarılar: "Kara listedeki müşteriden sipariş" uyarısı (BLACKLIST_ORDER).

      dbo.SmartAlertBlacklistCustomers          Şirketin kara listesindeki müşteri: ad soyad, telefon, e-posta, not. Firma Uyarı
                                                Ayarları'nda kendisi yazar; telefon ya da e-postadan en az biri doludur.
      dbo.SmartAlertOrders.BlacklistCustomerId  Siparişin müşterisi kara listedeyse o kayıt; sipariş okunurken telefon (son 10 hane)
                                                ya da e-postayla eşleşir. Müşterinin kendi bilgisi siparişte yine tutulmaz. Kayıt
                                                listeden silinince boşalır (uyarı da sona erer).

    Ön koşul: 2026-12-14/AddSmartAlerts.sql. İdempotenttir. API açılırken çalışır (gömülü: SmartAlertBlacklist.Tables.sql,
    AppSchemaInstaller). GO ve süslü ayraç kullanılmaz (EF, script'i biçim metni olarak okur). Kolon boyları
    Infrastructure/SmartAlerts.Persistance/Context/Configurations/SmartAlertConfigurations.cs ile aynıdır.
*/
SET QUOTED_IDENTIFIER ON;
SET XACT_ABORT ON;
SET NOCOUNT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    IF OBJECT_ID(N'dbo.SmartAlertBlacklistCustomers', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.SmartAlertBlacklistCustomers
        (
            Id           UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_SmartAlertBlacklistCustomers PRIMARY KEY DEFAULT NEWID(),
            CompanyId    UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_SmartAlertBlacklistCustomers_Companies REFERENCES dbo.Companies (Id),
            FullName     NVARCHAR(200)    NOT NULL,
            Phone        NVARCHAR(30)     NULL,
            Email        NVARCHAR(200)    NULL,
            Note         NVARCHAR(300)    NULL,
            CreatedDate  DATETIME2        NOT NULL CONSTRAINT DF_SmartAlertBlacklistCustomers_CreatedDate DEFAULT SYSUTCDATETIME(),
            UpdatedDate  DATETIME2        NOT NULL CONSTRAINT DF_SmartAlertBlacklistCustomers_UpdatedDate DEFAULT SYSUTCDATETIME()
        );
        CREATE INDEX IX_SmartAlertBlacklistCustomers_CompanyId ON dbo.SmartAlertBlacklistCustomers (CompanyId);
    END

    -- Aynı çalıştırmada açılan tablo ve kolon derlemede görünmez; kolon ve dizin ayrı çalıştırılır.
    IF COL_LENGTH(N'dbo.SmartAlertOrders', N'BlacklistCustomerId') IS NULL
        EXEC (N'ALTER TABLE dbo.SmartAlertOrders
                ADD BlacklistCustomerId UNIQUEIDENTIFIER NULL
                    CONSTRAINT FK_SmartAlertOrders_BlacklistCustomers REFERENCES dbo.SmartAlertBlacklistCustomers (Id) ON DELETE SET NULL');

    -- Yalnız eşleşen siparişleri taşır (küçük kalır); listeden silinen kaydın siparişleri bununla bulunur.
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_SmartAlertOrders_BlacklistCustomerId' AND object_id = OBJECT_ID(N'dbo.SmartAlertOrders'))
        EXEC (N'CREATE INDEX IX_SmartAlertOrders_BlacklistCustomerId ON dbo.SmartAlertOrders (BlacklistCustomerId)
                INCLUDE (CompanyId, CompanyExtensionId, OrderDate, StatusCode) WHERE BlacklistCustomerId IS NOT NULL');

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;
    THROW;
END CATCH
