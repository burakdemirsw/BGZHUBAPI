/*
    RAFTAKİP → Ayarlar: ürün ve sipariş aktarımında mağaza başına tek yöntem (kullanıcı isteği, 2026-12-21).

    - dbo.WmsSyncStates.TransferModeCode (WmsSyncSource): 1 Arka plan servisi, 2 Webhook, 3 Manuel. Satır başına tek değer olduğundan
      iki yöntem aynı anda açık olamaz. Var olan satırlar 1 (arka plan servisi) olur: bugüne kadarki davranış budur.
    - dbo.WmsSyncStates.RunRequestedDate: "Şimdi aktar" ya da webhook'ta ilk aktarım istendi. Webhook / Manuel mağazayı arka plan işi
      yalnız bu doluyken tarar; aktarım bitince API boşaltır.

    Eski şirket ayarı "OrderSync.WebhookEnabled" (siparişi bildirimle de al) artık okunmaz; bildirim mağazanın yöntemi Webhook olunca alınır.
    Tanımı pasife alınır (ayar ekranında görünmesin), şirket değerlerine dokunulmaz.

    Firma veritabanlarında çalışır (Wms öneki basılırken atılır):
      tools/company-db/Update-CompanyDatabases.ps1 -ScriptPath <bu dosya>

    SIRA: yeni API yayınlanmadan ÖNCE (API kolonları okur). Yalnız ekler, idempotenttir.
*/
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
GO

IF COL_LENGTH(N'dbo.WmsSyncStates', N'TransferModeCode') IS NULL
    ALTER TABLE dbo.WmsSyncStates ADD TransferModeCode TINYINT NOT NULL
        CONSTRAINT DF_WmsSyncStates_TransferModeCode DEFAULT 1 WITH VALUES;
GO

IF COL_LENGTH(N'dbo.WmsSyncStates', N'RunRequestedDate') IS NULL
    ALTER TABLE dbo.WmsSyncStates ADD RunRequestedDate DATETIME2 NULL;
GO

UPDATE dbo.WmsSettingDefinitions
SET IsActive = 0, UpdatedDate = GETUTCDATE()
WHERE SettingKey = N'OrderSync.WebhookEnabled' AND IsActive = 1;
GO
