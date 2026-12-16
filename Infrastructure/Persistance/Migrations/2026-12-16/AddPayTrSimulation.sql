/*
    Kartla ödemenin deneme ortamı (Lisanslar > Kartla Ödeme > Deneme ortamı): PayTR'ye gidilmeden ödemenin sonucu ekranda
    seçilir, lisans ve kredi gerçek ödemedeki gibi tanımlanır.

      dbo.PayTrSettings.IsSimulationMode   0 (varsayılan): kapalı; 1: listedeki kullanıcıların ödemesi PayTR'ye gitmez.
      dbo.PayTrSettings.SimulationEmails   Deneme ortamını kullanacak e-postalar (küçük harf, virgülle; en fazla 1000).

    Kolonlar 0 / NULL ile eklenir: var olan ayarda davranış değişmez. İdempotenttir (kolon varsa hiçbir şey yapmaz). API
    açılırken de çalışır (gömülü: PayTrSimulation.Fields.sql, AppSchemaInstaller); API'nin bu sürümü kolonlar olmadan Aboneliğim
    ekranını açamaz. GO ve süslü ayraç kullanılmaz (EF, script'i biçim metni olarak okur).
    Önkoşul: 2026-12-13/AddPayTrSettings.sql.
*/
IF COL_LENGTH(N'dbo.PayTrSettings', N'IsSimulationMode') IS NULL
    ALTER TABLE dbo.PayTrSettings ADD IsSimulationMode BIT NOT NULL
        CONSTRAINT DF_PayTrSettings_IsSimulationMode DEFAULT (0);

IF COL_LENGTH(N'dbo.PayTrSettings', N'SimulationEmails') IS NULL
    ALTER TABLE dbo.PayTrSettings ADD SimulationEmails NVARCHAR(1000) NULL;
