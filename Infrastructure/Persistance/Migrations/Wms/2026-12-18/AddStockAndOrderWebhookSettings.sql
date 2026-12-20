/*
    Stok motoru ve webhook ile sipariş alma için WMS ayar tanımları (Esra Helvacı depo geçişi, 1. adım):
      - OrderSync.WebhookEnabled   : sitenin sipariş bildirimi gelince siparişi WMS'e aktarmak. Varsayılan KAPALI; şirket açar.
      - Stock.ReturnWarehouseCode  : iade kabul edilen ürünün gireceği depo (boş).
      - Stock.DefectWarehouseCode  : defolu ürünün ayrıldığı depo (boş).

    Nerede çalışır: ana veritabanında (BgzHub) bu hâliyle; açık firma veritabanlarında tools/company-db/Update-CompanyDatabases.ps1
    aynı script'i "Wms" önekini atarak çalıştırır. Ayar tanımı ortak tanımdır (CompanyId yok); şirketin değeri
    WmsCompanySettings'tedir ve bu script şirket değeri yazmaz.

    - Yalnız ekler: var olan tanım ve değer değişmez. İdempotenttir.
    - CreateWmsDatabase.sql'deki tanım listesiyle aynıdır.
*/
USE BgzHub;
GO
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
GO

DECLARE @SystemUserId UNIQUEIDENTIFIER = (SELECT TOP 1 t.CreatedUserId FROM dbo.WmsItemTypes t ORDER BY t.ItemTypeCode);
IF @SystemUserId IS NULL THROW 50001, N'dbo.WmsItemTypes boş: önce temel WMS tanımları yazılmalı.', 1;

MERGE dbo.WmsSettingDefinitions AS target
USING (VALUES
    (N'INTEGRATION', N'OrderSync.WebhookEnabled', N'Siparişleri sitenin bildirimiyle al', N'Açıkken sitede sipariş oluşunca ya da değişince sipariş hemen aktarılır. Kapalıyken sipariş yalnız zamanlanmış taramayla gelir.', N'bool',   N'switch', N'false', NULL, NULL, 30),
    (N'STOCK',       N'Stock.ReturnWarehouseCode', N'İade deposu',                        N'İade kabul edilen ürünün girdiği depo.',                                                                                    N'string', N'text',   NULL,     NULL, NULL, 20),
    (N'STOCK',       N'Stock.DefectWarehouseCode', N'Defolu deposu',                      N'Defolu çıkan ürünün ayrıldığı depo.',                                                                                       N'string', N'text',   NULL,     NULL, NULL, 30)
) AS source (CategoryCode, SettingKey, DisplayName, Description, DataType, InputType, DefaultValue, MinValue, MaxValue, SortOrder)
ON target.SettingKey = source.SettingKey
WHEN NOT MATCHED THEN
    INSERT (Id, CreatedUserId, LastUpdatedUserId, CategoryCode, SettingKey, DisplayName, Description, DataType, InputType, DefaultValue, MinValue, MaxValue, SortOrder)
    VALUES (NEWID(), @SystemUserId, @SystemUserId, source.CategoryCode, source.SettingKey, source.DisplayName, source.Description,
            source.DataType, source.InputType, source.DefaultValue, source.MinValue, source.MaxValue, source.SortOrder);
GO
