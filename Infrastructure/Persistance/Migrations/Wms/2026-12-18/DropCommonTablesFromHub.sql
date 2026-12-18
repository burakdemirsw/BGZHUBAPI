/*
    BgzHub'dan WMS'in kalan ortak tablolarını kaldırır (3. adım; 1. adım: DropFirmTablesFromHub.sql).

    Ne zaman: ortak tanımları firma veritabanından okuyan, iade talebi numarasını WmsReturnClaimSequences'ten, adres listesini
    AddressDistricts / AddressQuarters'tan alan API yayınlandıktan SONRA. Eski API bu tabloları okur; yayından önce
    çalıştırılırsa seçim listeleri, iade talebi açılışı ve sohbetteki adres formu bozulur.

    Kaldırılanlar: Wms önekli, Sipariş Takip & İade'nin olmayan bütün tablolar (CompanyId taşımayan ortak tanımlar: il, ülke,
    para birimi, durum kodları… ve WMS'in sayaç tablosu WmsCodeSequences). Bir kopyaları her firma veritabanında ve şablonda
    (BgzFirma_Sablon) durur.
    Kalanlar: Sipariş Takip & İade tabloları (WmsReturnClaim…, WmsOrderTracking…, WmsBeforeReturn…, WmsAfterReturn…,
    WmsOrderShipment…; sayaç WmsReturnClaimSequences dahil).

    Güvenlik: yalnız BgzHub'da çalışır. Şablon, yeni sayaç tablosu ya da adres tabloları yoksa; şablonda karşılığı olmayan
    tablo varsa; kalan bir tablo, görünüm ya da yordam bunlara bağlıysa hiçbir şey silinmez. Silmeden önce eski 'RC' sayacı
    yeni sayaca işlenir (büyük olan kalır). Tek işlemdedir; tekrar çalıştırılabilir. Firma veritabanlarına basılmaz.
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;

IF DB_NAME() <> N'BgzHub'
    THROW 50000, N'Yalnız ana veritabanında (BgzHub) çalışır.', 1;
IF DB_ID(N'BgzFirma_Sablon') IS NULL
    THROW 50001, N'Önce şablon kurulmalı: tools/company-db/New-TemplateDatabase.ps1.', 1;
IF OBJECT_ID(N'dbo.WmsReturnClaimSequences', N'U') IS NULL
    THROW 50004, N'Önce Migrations/Wms/2026-12-18/AddReturnClaimSequences.sql çalıştırılmalı.', 1;
IF OBJECT_ID(N'dbo.AddressQuarters', N'U') IS NULL OR NOT EXISTS (SELECT 1 FROM dbo.AddressQuarters)
    THROW 50005, N'Önce Migrations/Storefront/2026-12-18/AddAddressGeography.sql çalıştırılmalı.', 1;

DECLARE @common TABLE (object_id int PRIMARY KEY, name sysname NOT NULL, firm_name sysname NOT NULL);

INSERT @common (object_id, name, firm_name)
SELECT t.object_id, t.name, STUFF(t.name, 1, 3, N'')
FROM sys.tables t
WHERE t.name LIKE N'Wms%'
  AND t.name NOT LIKE N'WmsReturnClaim%' AND t.name NOT LIKE N'WmsOrderTracking%' AND t.name NOT LIKE N'WmsBeforeReturn%'
  AND t.name NOT LIKE N'WmsAfterReturn%' AND t.name NOT LIKE N'WmsOrderShipment%';

IF NOT EXISTS (SELECT 1 FROM @common)
BEGIN
    PRINT N'Ortak WMS tablosu kalmamış; yapılacak bir şey yok.';
    RETURN;
END

-- Şablonda karşılığı olmayan tablo silinmez: yeni firma veritabanı o tabloyu bulamaz.
DECLARE @missing sysname = (SELECT TOP (1) c.name FROM @common c
                            WHERE OBJECT_ID(N'BgzFirma_Sablon.dbo.' + QUOTENAME(c.firm_name), N'U') IS NULL ORDER BY c.name);
IF @missing IS NOT NULL
BEGIN
    DECLARE @m1 nvarchar(400) = CONCAT(N'Şablonda karşılığı yok: ', @missing, N'. Önce şablon güncellenmeli.');
    THROW 50002, @m1, 1;
END

-- Kalan bir tablo bunlara yabancı anahtarla bağlıysa (ör. sipariş takip tablosu) silinmez.
DECLARE @referrer nvarchar(400) = (SELECT TOP (1) CONCAT(OBJECT_NAME(fk.parent_object_id), N' -> ', OBJECT_NAME(fk.referenced_object_id))
                                   FROM sys.foreign_keys fk
                                   WHERE fk.referenced_object_id IN (SELECT object_id FROM @common)
                                     AND fk.parent_object_id NOT IN (SELECT object_id FROM @common));
IF @referrer IS NOT NULL
BEGIN
    DECLARE @m2 nvarchar(500) = CONCAT(N'Kalan bir tablo bunlara bağlı: ', @referrer, N'. Silinmedi.');
    THROW 50006, @m2, 1;
END

-- Bunları okuyan görünüm / yordam / fonksiyon varsa silinmez (tablonun kendi kısıtları ve tetikleyicileri sayılmaz).
DECLARE @module nvarchar(400) = (SELECT TOP (1) CONCAT(OBJECT_NAME(d.referencing_id), N' -> ', OBJECT_NAME(d.referenced_id))
                                 FROM sys.sql_expression_dependencies d
                                 JOIN sys.objects o ON o.object_id = d.referencing_id
                                 WHERE d.referenced_id IN (SELECT object_id FROM @common)
                                   AND d.referencing_id NOT IN (SELECT object_id FROM @common)
                                   AND o.parent_object_id NOT IN (SELECT object_id FROM @common));
IF @module IS NOT NULL
BEGIN
    DECLARE @m3 nvarchar(500) = CONCAT(N'Bunları okuyan nesne var: ', @module, N'. Silinmedi.');
    THROW 50007, @m3, 1;
END

DECLARE @SystemUserId UNIQUEIDENTIFIER = (SELECT TOP (1) Id FROM dbo.Users ORDER BY CreatedDate, Id);
DECLARE @tables int = (SELECT COUNT(*) FROM @common),
        @rows bigint = (SELECT SUM(p.rows) FROM @common c JOIN sys.partitions p ON p.object_id = c.object_id AND p.index_id IN (0, 1));
DECLARE @fks nvarchar(max), @drops nvarchar(max), @fkCount int;

SELECT @fks = STRING_AGG(CAST(N'ALTER TABLE dbo.' + QUOTENAME(OBJECT_NAME(fk.parent_object_id)) + N' DROP CONSTRAINT ' + QUOTENAME(fk.name) AS nvarchar(max)), N'; '),
       @fkCount = COUNT(*)
FROM sys.foreign_keys fk
WHERE fk.parent_object_id IN (SELECT object_id FROM @common);

SELECT @drops = STRING_AGG(CAST(N'DROP TABLE dbo.' + QUOTENAME(c.name) AS nvarchar(max)), N'; ') FROM @common c;

BEGIN TRANSACTION;
    -- Eski 'RC' sayacı (iade talebi numarası) yeni sayaca: büyük olan kalır.
    IF OBJECT_ID(N'dbo.WmsCodeSequences', N'U') IS NOT NULL
        EXEC sys.sp_executesql N'
            MERGE dbo.WmsReturnClaimSequences WITH (HOLDLOCK) AS t
            USING (SELECT CompanyId, LastNumber FROM dbo.WmsCodeSequences WHERE SequenceCode = N''RC'') AS s
                ON t.CompanyId = s.CompanyId
            WHEN MATCHED AND t.LastNumber < s.LastNumber THEN
                UPDATE SET LastNumber = s.LastNumber, UpdatedDate = GETUTCDATE()
            WHEN NOT MATCHED BY TARGET THEN
                INSERT (CompanyId, LastNumber, CreatedUserId, LastUpdatedUserId)
                VALUES (s.CompanyId, s.LastNumber, @u, @u);', N'@u uniqueidentifier', @SystemUserId;

    IF @fks IS NOT NULL EXEC (@fks);
    EXEC (@drops);
COMMIT TRANSACTION;

SELECT CONCAT(N'Kaldırıldı: ', @tables, N' tablo (', ISNULL(@rows, 0), N' satır), ', ISNULL(@fkCount, 0),
              N' yabancı anahtar. Kalan Wms tablosu: ', (SELECT COUNT(*) FROM sys.tables WHERE name LIKE N'Wms%'), N'.') AS Sonuc;
