/*
    NebimAI_WMS: önekli eski tabloları (WMS_*, cd*, bs*, pr*) kaldırır.

    Neden: CreateWmsDatabase.sql tablo önekleri kaldırılmadan önce de çalıştırıldığı için her tablonun
    önekli eski bir kopyası kaldı. Eski kopyalarda yalnızca başlangıç verisi var; aynı veri yeni tablolarda da mevcut.

    Güvenlik: Başlangıç verisi taşıyan tablolar dışında satır içeren eski tablo varsa script hiçbir şey silmeden durur.
    Tekrar çalıştırılabilir (eski tablo kalmadıysa hiçbir şey yapmaz).
*/
USE NebimAI_WMS;
GO

SET NOCOUNT ON;

DECLARE @LegacyTables TABLE (ObjectId INT PRIMARY KEY, TableName SYSNAME);

INSERT @LegacyTables (ObjectId, TableName)
SELECT t.object_id, t.name
FROM sys.tables t
WHERE t.name LIKE N'WMS[_]%'
   OR t.name COLLATE Latin1_General_CS_AS LIKE N'cd[A-Z]%'
   OR t.name COLLATE Latin1_General_CS_AS LIKE N'bs[A-Z]%'
   OR t.name COLLATE Latin1_General_CS_AS LIKE N'pr[A-Z]%';

-- Başlangıç verisi taşıyan eski tablolar; bunların dışında dolu tablo varsa gerçek veri olabilir.
DECLARE @SeedTables TABLE (TableName SYSNAME PRIMARY KEY);
INSERT @SeedTables VALUES
    (N'bsCurrAccType'), (N'bsCurrAccTypeDesc'), (N'cdCurrency'), (N'cdCurrencyDesc'),
    (N'cdPaymentMethod'), (N'cdPaymentMethodDesc'), (N'cdShipmentMethod'), (N'cdShipmentMethodDesc'),
    (N'WMS_CustomerCommunicationTypes'), (N'WMS_ItemBarcodeTypes'), (N'WMS_ItemTypes'),
    (N'WMS_OrderStatusMappings'), (N'WMS_PickingTypes'), (N'WMS_ShelfCountTypes'), (N'WMS_WarehouseTypes');

DECLARE @UnexpectedData NVARCHAR(MAX) =
(
    SELECT STRING_AGG(CAST(l.TableName AS NVARCHAR(MAX)), N', ')
    FROM @LegacyTables l
    WHERE l.TableName NOT IN (SELECT TableName FROM @SeedTables)
      AND EXISTS (SELECT 1 FROM sys.partitions p WHERE p.object_id = l.ObjectId AND p.index_id IN (0, 1) AND p.rows > 0)
);

IF @UnexpectedData IS NOT NULL
BEGIN
    RAISERROR(N'Silme iptal edildi: şu eski tablolarda başlangıç verisi dışında satır var: %s', 16, 1, @UnexpectedData);
    RETURN;
END

DECLARE @Sql NVARCHAR(MAX) = N'';

-- 1) Eski tablolara giren/çıkan tüm FK'lar
SELECT @Sql += N'ALTER TABLE ' + QUOTENAME(OBJECT_SCHEMA_NAME(fk.parent_object_id)) + N'.' + QUOTENAME(OBJECT_NAME(fk.parent_object_id))
             + N' DROP CONSTRAINT ' + QUOTENAME(fk.name) + N';' + CHAR(10)
FROM sys.foreign_keys fk
WHERE fk.parent_object_id IN (SELECT ObjectId FROM @LegacyTables)
   OR fk.referenced_object_id IN (SELECT ObjectId FROM @LegacyTables);

-- 2) Eski tablolar
SELECT @Sql += N'DROP TABLE dbo.' + QUOTENAME(TableName) + N';' + CHAR(10)
FROM @LegacyTables;

IF @Sql = N''
BEGIN
    PRINT N'Silinecek eski tablo yok.';
    RETURN;
END

BEGIN TRANSACTION;
    EXEC sys.sp_executesql @Sql;
COMMIT TRANSACTION;

DECLARE @DroppedCount INT = (SELECT COUNT(*) FROM @LegacyTables);
PRINT CONCAT(N'Silinen eski tablo sayısı: ', @DroppedCount);
GO
