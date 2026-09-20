/*
    WMS tablolarındaki (dbo.Wms*) satır sayılarını listeler.

    İki sonuç kümesi döner:
      1) Hızlı sayım — sys.partitions metadata'sından okunur, tabloları taramaz.
         Çok büyük tablolarda anlıktır; nadiren birkaç satır sapabilir.
      2) Kesin sayım — her tablo için COUNT_BIG(*) çalıştırılır (dinamik SQL).
         Tablo listesi sys.tables'tan gelir, yeni tablo eklenince script değişmez.

    Tablo listesi dinamiktir: kod tarafında sabit tablo adı yoktur.
*/
USE NebimAI;
GO

SET NOCOUNT ON;

-- ══════════════════════════════════════════════════════════════════════════
-- 1) Hızlı sayım (metadata)
-- ══════════════════════════════════════════════════════════════════════════
SELECT t.name                AS TableName,
       SUM(p.rows)           AS [RowCount]
FROM sys.tables t
JOIN sys.partitions p ON p.object_id = t.object_id
                     AND p.index_id IN (0, 1)   -- 0 heap, 1 clustered index
WHERE t.is_ms_shipped = 0
  AND SCHEMA_NAME(t.schema_id) = N'dbo'
  AND t.name LIKE N'Wms%'
GROUP BY t.name
ORDER BY SUM(p.rows) DESC, t.name;
GO

-- ══════════════════════════════════════════════════════════════════════════
-- 2) Kesin sayım (COUNT_BIG)
-- ══════════════════════════════════════════════════════════════════════════
DECLARE @Sql NVARCHAR(MAX) = N'';

SELECT @Sql += N'UNION ALL SELECT ' + QUOTENAME(t.name, N'''') + N', COUNT_BIG(*) FROM dbo.' + QUOTENAME(t.name) + NCHAR(10)
FROM sys.tables t
WHERE t.is_ms_shipped = 0
  AND SCHEMA_NAME(t.schema_id) = N'dbo'
  AND t.name LIKE N'Wms%';

IF @Sql = N''
BEGIN
    PRINT N'dbo şemasında Wms ile başlayan tablo yok.';
    RETURN;
END

-- İlk 'UNION ALL ' (10 karakter) atılır; kalan blok tek sorgu olarak sıralanır.
SET @Sql = N'SELECT TableName, [RowCount]' + NCHAR(10)
         + N'FROM (' + NCHAR(10) + STUFF(@Sql, 1, 10, N'') + N') x (TableName, [RowCount])' + NCHAR(10)
         + N'ORDER BY [RowCount] DESC, TableName;';

EXEC sys.sp_executesql @Sql;
GO
