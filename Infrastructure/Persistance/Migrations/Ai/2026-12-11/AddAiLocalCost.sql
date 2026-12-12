-- =====================================================================================
-- Döviz kurları ve AI maliyetinin yerel para birimi (LocalCurrencyCode = 'TRY') karşılığı.
--   dbo.ExchangeRates : döviz kurları; EXCHANGE_RATE_SYNC işi saatte bir TCMB bülteninden (kurlar/today.xml) yazar.
--                       Aynı bülten (Source + CurrencyCode + LocalCurrencyCode + RateDate) tek satırdır, tekrar
--                       çekilince güncellenir. Döviz Kurları ekranı (/admin/exchange-rates) bu tabloyu listeler.
--     CurrencyCode      : döviz (USD, EUR, GBP...; işin "Çekilen dövizler" parametresi). Değerler 1 birim içindir.
--     LocalCurrencyCode : kurun karşılığı olan yerel para birimi ('TRY'; TCMB kurları TL karşılığıdır)
--     RateDate          : bültenin tarihi (TCMB iş günü 15:30 civarı yayımlar; hafta sonu / tatilde bülten yoktur)
--     ForexSelling      : döviz satış kuru; AI maliyeti bununla yerel paraya çevrilir.
--   dbo.AiRequestLogs :
--     LocalCurrencyCode : maliyetin çevrildiği yerel para birimi ('TRY'); kur henüz yoksa boş
--     ExchangeRate      : log yazılırken geçerli USD kuru, LocalCurrencyCode karşılığı (en son bülten)
--     LocalCost         : CostUsd * ExchangeRate
--   Kur yokken yazılan loglar (ve bu script'ten önceki loglar) EXCHANGE_RATE_SYNC işi tarafından logun gününe ait
--   bülten kuruyla doldurulur. Script'in önceki hâlinin kurduğu AiRequestLogs.UsdTryRate / CostTry kolonları
--   ExchangeRate / LocalCost adıyla, içindeki değerlerle taşınır.
--
-- API bu script'i açılırken kendisi çalıştırır (gömülü kaynak: AiLocalCost.Tables.sql). Elle çalıştırmak da
-- güvenlidir: tablo / kolon / index varsa bir şey yapmaz. GO ve süslü parantez kullanılmaz (EF ExecuteSqlRaw).
-- Aynı toplu işte eklenen kolonu kullanan komutlar EXEC ile çalışır (kolon derleme anında henüz yoktur).
-- =====================================================================================
IF OBJECT_ID(N'dbo.ExchangeRates', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ExchangeRates
    (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_ExchangeRates PRIMARY KEY CONSTRAINT DF_ExchangeRates_Id DEFAULT (NEWID()),
        Source NVARCHAR(20) NOT NULL,
        CurrencyCode NVARCHAR(3) NOT NULL,
        LocalCurrencyCode NVARCHAR(10) NOT NULL CONSTRAINT DF_ExchangeRates_LocalCurrencyCode DEFAULT (N'TRY'),
        RateDate DATE NOT NULL,
        BulletinNo NVARCHAR(30) NULL,
        ForexBuying DECIMAL(18, 6) NOT NULL,
        ForexSelling DECIMAL(18, 6) NOT NULL,
        BanknoteBuying DECIMAL(18, 6) NULL,
        BanknoteSelling DECIMAL(18, 6) NULL,
        LastFetchedDate DATETIME2 NOT NULL,
        CreatedDate DATETIME2 NOT NULL CONSTRAINT DF_ExchangeRates_CreatedDate DEFAULT (GETDATE()),
        UpdatedDate DATETIME2 NOT NULL CONSTRAINT DF_ExchangeRates_UpdatedDate DEFAULT (GETDATE())
    );
END;

-- Önceki hâlde LocalCurrencyCode yoktu: var olan kurlar TCMB'nin TL karşılığıdır
IF COL_LENGTH(N'dbo.ExchangeRates', N'LocalCurrencyCode') IS NULL
    ALTER TABLE dbo.ExchangeRates ADD LocalCurrencyCode NVARCHAR(10) NOT NULL
        CONSTRAINT DF_ExchangeRates_LocalCurrencyCode DEFAULT (N'TRY');

-- Tekil anahtar yerel para birimini de kapsar (önceki index: Source + CurrencyCode + RateDate)
IF EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.ExchangeRates') AND name = N'UX_ExchangeRates_Source_Currency_Date')
    DROP INDEX UX_ExchangeRates_Source_Currency_Date ON dbo.ExchangeRates;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.ExchangeRates') AND name = N'UX_ExchangeRates_Source_Currency_Local_Date')
    EXEC (N'CREATE UNIQUE INDEX UX_ExchangeRates_Source_Currency_Local_Date ON dbo.ExchangeRates (Source, CurrencyCode, LocalCurrencyCode, RateDate)');

-- AiRequestLogs: önceki adlar (UsdTryRate / CostTry) değerleriyle taşınır
IF COL_LENGTH(N'dbo.AiRequestLogs', N'UsdTryRate') IS NOT NULL AND COL_LENGTH(N'dbo.AiRequestLogs', N'ExchangeRate') IS NULL
    EXEC sp_rename N'dbo.AiRequestLogs.UsdTryRate', N'ExchangeRate', N'COLUMN';

IF COL_LENGTH(N'dbo.AiRequestLogs', N'CostTry') IS NOT NULL AND COL_LENGTH(N'dbo.AiRequestLogs', N'LocalCost') IS NULL
    EXEC sp_rename N'dbo.AiRequestLogs.CostTry', N'LocalCost', N'COLUMN';

IF COL_LENGTH(N'dbo.AiRequestLogs', N'ExchangeRate') IS NULL
    ALTER TABLE dbo.AiRequestLogs ADD ExchangeRate DECIMAL(18, 6) NULL;

IF COL_LENGTH(N'dbo.AiRequestLogs', N'LocalCost') IS NULL
    ALTER TABLE dbo.AiRequestLogs ADD LocalCost DECIMAL(18, 8) NULL;

-- Kolon ilk eklenirken, taşınan TL maliyetlerinin para birimi yazılır (bir kez çalışır)
IF COL_LENGTH(N'dbo.AiRequestLogs', N'LocalCurrencyCode') IS NULL
BEGIN
    ALTER TABLE dbo.AiRequestLogs ADD LocalCurrencyCode NVARCHAR(10) NULL;
    EXEC (N'UPDATE dbo.AiRequestLogs SET LocalCurrencyCode = N''TRY'' WHERE LocalCost IS NOT NULL AND LocalCurrencyCode IS NULL');
END;
