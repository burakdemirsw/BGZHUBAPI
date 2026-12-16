/*
    AI kredisi dolarla seçilir: müşteri yükleyeceği tutarı lisanslar gibi dolar olarak seçer, ödeme güncel TCMB kuruyla TL alınır.

      dbo.AiCreditSettings.MinLoadUsd, MaxLoadUsd   Bir yüklemede seçilebilecek en az / en çok tutar (USD, KDV hariç).
      dbo.AiCreditSettings.PresetUsdAmounts         Hazır tutarlar (USD), virgülle.

    Tutarlar Lisanslar > Kredi Ayarları'ndan değiştirilir. Eski TL kolonları (MinLoadAmount, MaxLoadAmount, PresetAmounts) artık
    okunmaz; API'nin eski sürümü çalışmaya devam etsin diye silinmez.

    İdempotenttir. API açılırken de çalışır (gömülü: AiCreditLoadUsd.Fields.sql, AppSchemaInstaller); API'nin bu sürümü kolonlar
    olmadan kredi ayarını okuyamaz. GO ve süslü ayraç kullanılmaz (EF, script'i biçim metni olarak okur).
    Önkoşul: 2026-12-13/AddAiCredits.sql.
*/
IF COL_LENGTH(N'dbo.AiCreditSettings', N'MinLoadUsd') IS NULL
    ALTER TABLE dbo.AiCreditSettings ADD MinLoadUsd DECIMAL(18, 2) NOT NULL
        CONSTRAINT DF_AiCreditSettings_MinLoadUsd DEFAULT (5);

IF COL_LENGTH(N'dbo.AiCreditSettings', N'MaxLoadUsd') IS NULL
    ALTER TABLE dbo.AiCreditSettings ADD MaxLoadUsd DECIMAL(18, 2) NOT NULL
        CONSTRAINT DF_AiCreditSettings_MaxLoadUsd DEFAULT (1000);

IF COL_LENGTH(N'dbo.AiCreditSettings', N'PresetUsdAmounts') IS NULL
    ALTER TABLE dbo.AiCreditSettings ADD PresetUsdAmounts NVARCHAR(200) NOT NULL
        CONSTRAINT DF_AiCreditSettings_PresetUsdAmounts DEFAULT (N'10,25,50,100');
