/*
    NebimAI_WMS: veritabanındaki TÜM tabloları kaldırır; ardından CreateWmsDatabase.sql ile şema temiz kurulur.

    Neden: Tablo adlandırması iki kez değişti (WMS_/cd/bs önekli → öneksiz → WMS_ önekli). CreateWmsDatabase.sql
    var olan tabloyu yeniden oluşturmadığı için eski kuşak tablolar ve eski FK'ları veritabanında kalıyordu.

    Güvenlik: Yalnızca başlangıç verisi taşıyan tablolarda satır olabilir; başka herhangi bir tabloda satır varsa
    script hiçbir şey silmeden durur. Başlangıç verisi CreateWmsDatabase.sql çalıştırıldığında yeniden yazılır.

    Kullanım: 1) ResetWmsDatabase.sql  2) CreateWmsDatabase.sql
*/
USE NebimAI_WMS;
GO

SET NOCOUNT ON;

-- Başlangıç verisi taşıyan tabloların öneksiz adları (her kuşakta: X, WMS_X, cdX, bsX).
DECLARE @SeedBaseNames TABLE (BaseName SYSNAME PRIMARY KEY);
INSERT @SeedBaseNames VALUES
    (N'CurrAccType'), (N'CurrAccTypeDesc'), (N'Currency'), (N'CurrencyDesc'),
    (N'PaymentMethod'), (N'PaymentMethodDesc'), (N'ShipmentMethod'), (N'ShipmentMethodDesc'),
    (N'CustomerCommunicationTypes'), (N'ItemBarcodeTypes'), (N'ItemTypes'), (N'OrderStatusMappings'),
    (N'PickingTypes'), (N'ShelfCountTypes'), (N'WarehouseTypes');

DECLARE @Tables TABLE (ObjectId INT PRIMARY KEY, TableName SYSNAME, BaseName SYSNAME);

INSERT @Tables (ObjectId, TableName, BaseName)
SELECT t.object_id,
       t.name,
       CASE
           WHEN t.name LIKE N'WMS[_]%' THEN SUBSTRING(t.name, 5, 128)
           WHEN t.name COLLATE Latin1_General_CS_AS LIKE N'cd[A-Z]%'
             OR t.name COLLATE Latin1_General_CS_AS LIKE N'bs[A-Z]%'
             OR t.name COLLATE Latin1_General_CS_AS LIKE N'pr[A-Z]%' THEN SUBSTRING(t.name, 3, 128)
           ELSE t.name
       END
FROM sys.tables t
WHERE t.is_ms_shipped = 0;

DECLARE @TablesWithData NVARCHAR(MAX) =
(
    SELECT STRING_AGG(CAST(tb.TableName AS NVARCHAR(MAX)), N', ')
    FROM @Tables tb
    WHERE tb.BaseName NOT IN (SELECT BaseName FROM @SeedBaseNames)
      AND EXISTS (SELECT 1 FROM sys.partitions p WHERE p.object_id = tb.ObjectId AND p.index_id IN (0, 1) AND p.rows > 0)
);

IF @TablesWithData IS NOT NULL
BEGIN
    RAISERROR(N'Sıfırlama iptal edildi: şu tablolarda başlangıç verisi dışında satır var: %s', 16, 1, @TablesWithData);
    RETURN;
END

DECLARE @Sql NVARCHAR(MAX) = N'';

SELECT @Sql += N'ALTER TABLE ' + QUOTENAME(OBJECT_SCHEMA_NAME(fk.parent_object_id)) + N'.' + QUOTENAME(OBJECT_NAME(fk.parent_object_id))
             + N' DROP CONSTRAINT ' + QUOTENAME(fk.name) + N';' + CHAR(10)
FROM sys.foreign_keys fk
WHERE fk.parent_object_id IN (SELECT ObjectId FROM @Tables);

SELECT @Sql += N'DROP TABLE ' + QUOTENAME(OBJECT_SCHEMA_NAME(ObjectId)) + N'.' + QUOTENAME(TableName) + N';' + CHAR(10)
FROM @Tables;

IF @Sql = N''
BEGIN
    PRINT N'Silinecek tablo yok.';
    RETURN;
END

BEGIN TRANSACTION;
    EXEC sys.sp_executesql @Sql;
COMMIT TRANSACTION;

DECLARE @DroppedCount INT = (SELECT COUNT(*) FROM @Tables);
PRINT CONCAT(N'Silinen tablo sayısı: ', @DroppedCount, N'. Şimdi CreateWmsDatabase.sql çalıştırılmalı.');
GO
