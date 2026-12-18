/*
    BgzHub'dan WMS firma tablolarını kaldırır (1. adım).

    WMS verisi şirketin kendi veritabanındadır (BgzFirma_*). Ana veritabanındaki firma tabloları 2026-12-15'teki geçişten
    kalan eski kopyalardı, API onları okumaz; yeni firma veritabanı artık şablondan (BgzFirma_Sablon) kurulur.

    Kaldırılanlar: şirketli (CompanyId) WMS tabloları, belge alt satırları (CompanyId'si yok, şirketli tabloya bağlı), bunlara
    dayanan görünümler ve Sipariş Takip tablosundan bunlara giden yabancı anahtar (WmsReturnClaimLines -> WmsBatch).
    Kalanlar: Sipariş Takip & İade tabloları. Ortak tanımlar (CompanyId'siz) ve WmsCodeSequences (iade talebi numarası, RC)
    API yayınından sonra DropCommonTablesFromHub.sql ile kalkar.

    Güvenlik: yalnız BgzHub'da çalışır. Şablon yoksa, şablonda karşılığı olmayan tablo varsa ya da firma veritabanı aktif
    olmayan bir şirketin satırı varsa hiçbir şey silinmez. Tek işlemdedir; tekrar çalıştırılabilir.
    Firma veritabanlarına basılmaz (Update-CompanyDatabases.ps1 değil, ana veritabanına elle).
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;

IF DB_NAME() <> N'BgzHub'
    THROW 50000, N'Yalnız ana veritabanında (BgzHub) çalışır.', 1;
IF DB_ID(N'BgzFirma_Sablon') IS NULL
    THROW 50001, N'Önce şablon kurulmalı: tools/company-db/New-TemplateDatabase.ps1.', 1;

DECLARE @firm TABLE (object_id int PRIMARY KEY, name sysname NOT NULL, firm_name sysname NOT NULL, has_company bit NOT NULL);

INSERT @firm (object_id, name, firm_name, has_company)
SELECT t.object_id, t.name, STUFF(t.name, 1, 3, N''),
       IIF(EXISTS (SELECT 1 FROM sys.columns c WHERE c.object_id = t.object_id AND c.name = N'CompanyId'), 1, 0)
FROM sys.tables t
WHERE t.name LIKE N'Wms%'
  AND t.name NOT LIKE N'WmsReturnClaim%' AND t.name NOT LIKE N'WmsOrderTracking%' AND t.name NOT LIKE N'WmsBeforeReturn%'
  AND t.name NOT LIKE N'WmsAfterReturn%' AND t.name NOT LIKE N'WmsOrderShipment%'
  AND t.name <> N'WmsCodeSequences'
  AND (EXISTS (SELECT 1 FROM sys.columns c WHERE c.object_id = t.object_id AND c.name = N'CompanyId')
       OR EXISTS (SELECT 1 FROM sys.foreign_keys fk
                  JOIN sys.tables r ON r.object_id = fk.referenced_object_id
                  WHERE fk.parent_object_id = t.object_id AND r.name LIKE N'Wms%'
                    AND EXISTS (SELECT 1 FROM sys.columns c WHERE c.object_id = r.object_id AND c.name = N'CompanyId')));

IF NOT EXISTS (SELECT 1 FROM @firm)
BEGIN
    PRINT N'Firma tablosu kalmamış; yapılacak bir şey yok.';
    RETURN;
END

-- Şablonda karşılığı olmayan tablo silinmez: yeni firma veritabanı o tabloyu bulamaz.
DECLARE @missing sysname = (SELECT TOP (1) f.name FROM @firm f
                            WHERE OBJECT_ID(N'BgzFirma_Sablon.dbo.' + QUOTENAME(f.firm_name), N'U') IS NULL ORDER BY f.name);
IF @missing IS NOT NULL
BEGIN
    DECLARE @m1 nvarchar(400) = CONCAT(N'Şablonda karşılığı yok: ', @missing, N'. Önce şablon güncellenmeli.');
    THROW 50002, @m1, 1;
END

-- Firma veritabanı aktif olmayan şirketin satırı silinmez (o şirketin verisi başka yerde yoktur).
DECLARE @sql nvarchar(max) = N'SELECT @n = 0';
SELECT @sql += N' + (SELECT COUNT_BIG(*) FROM dbo.' + QUOTENAME(f.name) + N' s WHERE NOT EXISTS (SELECT 1 FROM dbo.CompanyDatabases d WHERE d.CompanyId = s.CompanyId AND d.Status = 1))'
FROM @firm f WHERE f.has_company = 1;
DECLARE @orphans bigint;
EXEC sp_executesql @sql, N'@n bigint OUTPUT', @orphans OUTPUT;
IF @orphans > 0
BEGIN
    DECLARE @m2 nvarchar(400) = CONCAT(N'Firma veritabanı aktif olmayan şirketlere ait ', @orphans, N' satır var; silinmedi.');
    THROW 50003, @m2, 1;
END

DECLARE @tables int = (SELECT COUNT(*) FROM @firm), @rows bigint = (SELECT SUM(p.rows) FROM @firm f JOIN sys.partitions p ON p.object_id = f.object_id AND p.index_id IN (0, 1));
DECLARE @views nvarchar(max), @fks nvarchar(max), @drops nvarchar(max), @viewCount int, @fkCount int;

SELECT @views = STRING_AGG(CAST(N'DROP VIEW dbo.' + QUOTENAME(v.name) AS nvarchar(max)), N'; '), @viewCount = COUNT(*)
FROM sys.views v
WHERE EXISTS (SELECT 1 FROM sys.sql_expression_dependencies d WHERE d.referencing_id = v.object_id AND d.referenced_id IN (SELECT object_id FROM @firm));

SELECT @fks = STRING_AGG(CAST(N'ALTER TABLE dbo.' + QUOTENAME(OBJECT_NAME(fk.parent_object_id)) + N' DROP CONSTRAINT ' + QUOTENAME(fk.name) AS nvarchar(max)), N'; '),
       @fkCount = COUNT(*)
FROM sys.foreign_keys fk
WHERE fk.referenced_object_id IN (SELECT object_id FROM @firm) OR fk.parent_object_id IN (SELECT object_id FROM @firm);

SELECT @drops = STRING_AGG(CAST(N'DROP TABLE dbo.' + QUOTENAME(f.name) AS nvarchar(max)), N'; ') FROM @firm f;

BEGIN TRANSACTION;
    IF @views IS NOT NULL EXEC (@views);
    IF @fks IS NOT NULL EXEC (@fks);
    EXEC (@drops);
COMMIT TRANSACTION;

SELECT CONCAT(N'Kaldırıldı: ', @tables, N' tablo (', ISNULL(@rows, 0), N' eski satır), ', ISNULL(@viewCount, 0), N' görünüm, ',
              ISNULL(@fkCount, 0), N' yabancı anahtar. Kalan Wms tablosu: ',
              (SELECT COUNT(*) FROM sys.tables WHERE name LIKE N'Wms%'), N'.') AS Sonuc;
