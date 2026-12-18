/*
    ⚠ 2026-12-18'den beri kullanılmaz: ana veritabanında yalnız Sipariş Takip & İade tabloları (canlı veri) kaldı; firma tabloları
      ve ortak tanımlar kaldırıldı (Migrations/Wms/2026-12-18/DropFirmTablesFromHub.sql, DropCommonTablesFromHub.sql).
      Script ana veritabanında hiçbir şey yapmadan durur. Firma veritabanı şablondan yeniden açılır
      (tools/company-db/New-CompanyDatabase.ps1).

    BgzHub: yalnızca WMS tablolarını (dbo.Wms*) kaldırır; ardından CreateWmsDatabase.sql ile şema temiz kurulur.

    Neden: Tablo adlandırması birkaç kez değişti (WMS_/cd/bs önekli → öneksiz → WMS_ → Wms) ve WMS ayrı
    veritabanından ana veritabanına taşındı. CreateWmsDatabase.sql var olan tabloyu yeniden oluşturmadığı için
    eski kuşak tablolar ve FK'ları geride kalıyor.

    ⚠ Bu script artık ANA veritabanında (BgzHub) çalışır. Bu yüzden iki koruma vardır:
      1) Yalnızca adı 'Wms' ile başlayan tablolar silinir — ana sistem tabloları (Users, Companies, Orders...)
         hiçbir koşulda silinmez.
      2) Başlangıç verisi dışında satır taşıyan bir WMS tablosu varsa script hiçbir şey silmeden durur.
         Bu koruma @Force = 1 ile kapatılabilir (şema değişikliğinde WMS verisi bilerek atılıyorsa).
         Koruma 1 her koşulda geçerlidir; @Force yalnızca veri kontrolünü atlar.

    Kullanım: 1) ResetWmsDatabase.sql  2) CreateWmsDatabase.sql  3) SeedWmsGeography.sql  4) SeedWmsQuarters.sql
              5) SeedWmsTaxOffices.sql
*/
USE BgzHub;
GO

SET NOCOUNT ON;

IF DB_NAME() = N'BgzHub' OR OBJECT_ID(N'dbo.CompanyDatabases', N'U') IS NOT NULL
BEGIN
    RAISERROR(N'Sıfırlama iptal edildi: ana veritabanında Sipariş Takip & İade verisi var; bu script artık kullanılmaz.', 16, 1);
    RETURN;
END

-- 1 yapıldığında WMS verisi (sipariş, gelen kutusu, senkron durumu...) uyarı vermeden silinir.
DECLARE @Force BIT = 0;

-- Başlangıç verisi taşıyan tabloların öneksiz adları.
DECLARE @SeedBaseNames TABLE (BaseName SYSNAME PRIMARY KEY);
INSERT @SeedBaseNames VALUES
    (N'CurrAccType'), (N'CurrAccTypeDesc'), (N'Currency'), (N'CurrencyDesc'),
    (N'PaymentMethod'), (N'PaymentMethodDesc'), (N'ShipmentMethod'), (N'ShipmentMethodDesc'),
    (N'CommunicationTypes'), (N'ItemBarcodeTypes'), (N'ItemTypes'), (N'OrderStatusMappings'),
    (N'PickingTypes'), (N'ShelfCountTypes'), (N'WarehouseTypes'),
    (N'InnerProcess'), (N'InnerProcessDesc'),
    -- Durum kod tablolari ve eslemeleri.
    (N'OrderStatus'), (N'OrderStatusDesc'), (N'ClaimStatus'), (N'ClaimStatusDesc'), (N'ClaimStatusMappings'),
    (N'ReturnReasons'),
    (N'AfterReturnClaimActions'),
    (N'OrderType'), (N'OrderTypeDesc'), (N'Process'), (N'ProcessDesc'),
    -- Kurulumda her sirkete acilan varsayilan ofis/depo ve vergi dairesi katalogu.
    (N'Offices'), (N'Warehouses'), (N'TaxOffice'), (N'TaxOfficeDesc'),
    -- Islem gunlugu kod tablolari ve WMS ayar katalogu (kurulumda seed edilir).
    (N'OperationModule'), (N'OperationModuleDesc'), (N'LogSeverity'), (N'LogSeverityDesc'),
    (N'SettingCategories'), (N'SettingCategoryDesc'), (N'SettingDefinitions'),
    -- SeedWmsGeography.sql ile dolan cografya tablolari.
    (N'Country'), (N'CountryDesc'), (N'State'), (N'StateDesc'),
    (N'City'), (N'CityDesc'), (N'District'), (N'DistrictDesc'),
    -- SeedWmsQuarters.sql ile dolan mahalle / koy listesi.
    (N'Quarter'),
    -- Eski kusak adlar: Customer adli donemden kalan (RenameCurrAcc.sql basilmamis) veritabaninda da calissin.
    (N'CustomerType'), (N'CustomerTypeDesc'), (N'CustomerCommunicationTypes');

DECLARE @Tables TABLE (ObjectId INT PRIMARY KEY, TableName SYSNAME, BaseName SYSNAME);

-- Koruma 1: yalnızca dbo şemasındaki Wms* tabloları. Eski kuşak adlar (WMS_x) da bu kalıba girer.
INSERT @Tables (ObjectId, TableName, BaseName)
SELECT t.object_id,
       t.name,
       CASE
           WHEN t.name LIKE N'WMS[_]%' THEN SUBSTRING(t.name, 5, 128)
           ELSE SUBSTRING(t.name, 4, 128)
       END
FROM sys.tables t
WHERE t.is_ms_shipped = 0
  AND SCHEMA_NAME(t.schema_id) = N'dbo'
  AND t.name LIKE N'Wms%';

-- Koruma 2: başlangıç verisi dışında satır var mı?
DECLARE @TablesWithData NVARCHAR(MAX) =
(
    SELECT STRING_AGG(CAST(tb.TableName AS NVARCHAR(MAX)), N', ')
    FROM @Tables tb
    WHERE tb.BaseName NOT IN (SELECT BaseName FROM @SeedBaseNames)
      AND EXISTS (SELECT 1 FROM sys.partitions p WHERE p.object_id = tb.ObjectId AND p.index_id IN (0, 1) AND p.rows > 0)
);

IF @Force = 0 AND @TablesWithData IS NOT NULL
BEGIN
    RAISERROR(N'Sıfırlama iptal edildi: şu tablolarda başlangıç verisi dışında satır var: %s', 16, 1, @TablesWithData);
    RETURN;
END

DECLARE @Sql NVARCHAR(MAX) = N'';

-- Yalnızca WMS tablolarından çıkan FK'lar bırakılır; dbo.Users / dbo.Companies'e giden FK'lar da bunların içindedir.
SELECT @Sql += N'ALTER TABLE ' + QUOTENAME(OBJECT_SCHEMA_NAME(fk.parent_object_id)) + N'.' + QUOTENAME(OBJECT_NAME(fk.parent_object_id))
             + N' DROP CONSTRAINT ' + QUOTENAME(fk.name) + N';' + CHAR(10)
FROM sys.foreign_keys fk
WHERE fk.parent_object_id IN (SELECT ObjectId FROM @Tables);

SELECT @Sql += N'DROP TABLE ' + QUOTENAME(OBJECT_SCHEMA_NAME(ObjectId)) + N'.' + QUOTENAME(TableName) + N';' + CHAR(10)
FROM @Tables;

IF @Sql = N''
BEGIN
    PRINT N'Silinecek WMS tablosu yok.';
    RETURN;
END

BEGIN TRANSACTION;
    EXEC sys.sp_executesql @Sql;
COMMIT TRANSACTION;

DECLARE @DroppedCount INT = (SELECT COUNT(*) FROM @Tables);
PRINT CONCAT(N'Silinen WMS tablosu sayısı: ', @DroppedCount, N'. Şimdi CreateWmsDatabase.sql çalıştırılmalı.');
GO
