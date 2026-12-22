/*
    Sipariş Takip & İade tablolarının adlarından Wms önekini kaldırır (ana veritabanı BgzHub; kullanıcı isteği, 2026-12-22).
      WmsReturnClaims → ReturnClaims, WmsOrderTrackingSettings → OrderTrackingSettings … (18 tablo)
    Anahtar, indeks ve kısıt adları da öneksiz olur (PK_WmsReturnClaims → PK_ReturnClaims, IX_WmsReturnClaims_Order →
    IX_ReturnClaims_Order); varsayılan değer kısıtları DF_<Tablo>_<Kolon> adını alır. Veri ve kolonlar değişmez.

    Geçiş sırası (API kesintisiz çalışsın diye):
      1. Bu script. Eski adlar eş ad (SYNONYM) olarak kalır: yayındaki eski API (1.0.0.237 ve öncesi) okuma / yazmaya
         onlarla devam eder; eski API yeniden açılırsa açılış scriptleri eski adla tablo kuramaz (ad dolu), yalnız hata yazar.
      2. Öneksiz adları kullanan API'nin yayını (WmsHubDbContext tablo adlarını WmsFirmTableNames ile öneksiz okur).
      3. DropHubOrderTrackingSynonyms.sql: eş adları siler, kargo numarası sayacının (SEQUENCE) önekini kaldırır.

    Tekrar çalıştırılabilir: adı değişmiş tabloya, öneksiz anahtara dokunmaz, silinmiş eş adı geri kurmaz. Hata olursa hiçbir şey
    değişmez (tek transaction). Canlıda uzun süren bir sorgu tabloyu tutuyorsa 15 sn bekler, sonra geri alır.
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET LOCK_TIMEOUT 15000;

IF DB_NAME() <> N'BgzHub'
    THROW 50000, N'Bu script yalnız ana veritabanında (BgzHub) çalışır.', 1;

DECLARE @Tables TABLE (OldName sysname NOT NULL PRIMARY KEY, NewName sysname NOT NULL UNIQUE);
INSERT INTO @Tables (OldName, NewName) VALUES
    (N'WmsAfterReturnClaimActions',         N'AfterReturnClaimActions'),
    (N'WmsBeforeReturnClaimInstructions',   N'BeforeReturnClaimInstructions'),
    (N'WmsOrderShipments',                  N'OrderShipments'),
    (N'WmsOrderTrackingPromotions',         N'OrderTrackingPromotions'),
    (N'WmsOrderTrackingSettingDefinitions', N'OrderTrackingSettingDefinitions'),
    (N'WmsOrderTrackingSettings',           N'OrderTrackingSettings'),
    (N'WmsReturnClaimAutoApprovalRules',    N'ReturnClaimAutoApprovalRules'),
    (N'WmsReturnClaimCargoCompanies',       N'ReturnClaimCargoCompanies'),
    (N'WmsReturnClaimCargos',               N'ReturnClaimCargos'),
    (N'WmsReturnClaimExcludedProducts',     N'ReturnClaimExcludedProducts'),
    (N'WmsReturnClaimLines',                N'ReturnClaimLines'),
    (N'WmsReturnClaimOrderStatusSettings',  N'ReturnClaimOrderStatusSettings'),
    (N'WmsReturnClaimPhotos',               N'ReturnClaimPhotos'),
    (N'WmsReturnClaimPolicies',             N'ReturnClaimPolicies'),
    (N'WmsReturnClaimReasons',              N'ReturnClaimReasons'),
    (N'WmsReturnClaims',                    N'ReturnClaims'),
    (N'WmsReturnClaimSequences',            N'ReturnClaimSequences'),
    (N'WmsReturnClaimStatus',               N'ReturnClaimStatus');

-- Bir tablo hem eski hem yeni adla duruyorsa (biri elle açılmış) hangisinin doğru olduğu bilinemez: dur.
IF EXISTS (SELECT 1 FROM @Tables t
           WHERE OBJECT_ID(N'dbo.' + QUOTENAME(t.OldName), N'U') IS NOT NULL
             AND OBJECT_ID(N'dbo.' + QUOTENAME(t.NewName)) IS NOT NULL)
    THROW 50001, N'Tablonun öneksiz adıyla başka bir nesne zaten var; hiçbir şey değiştirilmedi.', 1;

-- Tabloların bugünkü kimliği ve son (öneksiz) adı: adı henüz değişmemiş olan eski adıyla bulunur.
DECLARE @Targets TABLE (ObjectId INT NOT NULL PRIMARY KEY, NewName sysname NOT NULL);
INSERT INTO @Targets (ObjectId, NewName)
SELECT COALESCE(OBJECT_ID(N'dbo.' + QUOTENAME(t.OldName), N'U'), OBJECT_ID(N'dbo.' + QUOTENAME(t.NewName), N'U')), t.NewName
FROM @Tables t
WHERE COALESCE(OBJECT_ID(N'dbo.' + QUOTENAME(t.OldName), N'U'), OBJECT_ID(N'dbo.' + QUOTENAME(t.NewName), N'U')) IS NOT NULL;

-- Yapılacak ad değişiklikleri; sıra: tablolar, anahtar / kısıtlar, indeksler (indeks yolu tablonun yeni adıyla verilir).
DECLARE @Renames TABLE (
    Seq      INT IDENTITY(1, 1) PRIMARY KEY,
    Kind     NVARCHAR(10)  NOT NULL,   -- TABLE / KEY / INDEX
    ObjectId INT           NOT NULL,   -- tablonun kimliği
    ObjName  NVARCHAR(600) NOT NULL,   -- sp_rename'e verilen ad
    NewName  sysname       NOT NULL);

INSERT INTO @Renames (Kind, ObjectId, ObjName, NewName)
SELECT N'TABLE', OBJECT_ID(N'dbo.' + QUOTENAME(t.OldName), N'U'), N'dbo.' + QUOTENAME(t.OldName), t.NewName
FROM @Tables t
WHERE OBJECT_ID(N'dbo.' + QUOTENAME(t.OldName), N'U') IS NOT NULL;

-- PK, UNIQUE, FK, CHECK: adındaki "_Wms" → "_" (FK_WmsReturnClaimLines_Headers → FK_ReturnClaimLines_Headers)
INSERT INTO @Renames (Kind, ObjectId, ObjName, NewName)
SELECT N'KEY', o.parent_object_id, N'dbo.' + QUOTENAME(o.name), REPLACE(o.name, N'_Wms', N'_')
FROM sys.objects o
JOIN @Targets t ON t.ObjectId = o.parent_object_id
WHERE o.type IN (N'PK', N'UQ', N'F', N'C') AND o.name LIKE N'%[_]Wms%';

-- Varsayılan değer kısıtları: SQL Server'ın verdiği adlar (DF__WmsReturn__Creat__36D1E92B) dahil DF_<Tablo>_<Kolon>
INSERT INTO @Renames (Kind, ObjectId, ObjName, NewName)
SELECT N'KEY', d.parent_object_id, N'dbo.' + QUOTENAME(d.name), N'DF_' + t.NewName + N'_' + c.name
FROM sys.default_constraints d
JOIN @Targets t ON t.ObjectId = d.parent_object_id
JOIN sys.columns c ON c.object_id = d.parent_object_id AND c.column_id = d.parent_column_id
WHERE d.name LIKE N'%Wms%';

-- Kısıt olmayan indeksler (IX_…, süzgeçli UQ_WmsReturnClaimCargos_OpenClaim)
INSERT INTO @Renames (Kind, ObjectId, ObjName, NewName)
SELECT N'INDEX', i.object_id, N'dbo.' + QUOTENAME(t.NewName) + N'.' + QUOTENAME(i.name), REPLACE(i.name, N'_Wms', N'_')
FROM sys.indexes i
JOIN @Targets t ON t.ObjectId = i.object_id
WHERE i.is_primary_key = 0 AND i.is_unique_constraint = 0 AND i.name LIKE N'%[_]Wms%';

-- Yeni ad doluysa dur: anahtar / kısıt adı şemada, indeks adı tablosunda tekildir.
IF EXISTS (SELECT 1 FROM @Renames r WHERE r.Kind = N'KEY' AND OBJECT_ID(N'dbo.' + QUOTENAME(r.NewName)) IS NOT NULL)
   OR EXISTS (SELECT 1 FROM @Renames r WHERE r.Kind = N'INDEX'
              AND EXISTS (SELECT 1 FROM sys.indexes i WHERE i.object_id = r.ObjectId AND i.name = r.NewName))
   OR EXISTS (SELECT 1 FROM @Renames WHERE Kind = N'KEY' GROUP BY NewName HAVING COUNT(*) > 1)
    THROW 50002, N'Öneksiz anahtar / kısıt / indeks adı başka bir nesnede kullanılıyor; hiçbir şey değiştirilmedi.', 1;

BEGIN TRANSACTION;

DECLARE @ObjName NVARCHAR(600), @NewName sysname, @ObjType NVARCHAR(20), @Done INT = 0;
DECLARE renames CURSOR LOCAL FAST_FORWARD FOR
    SELECT ObjName, NewName, CASE Kind WHEN N'INDEX' THEN N'INDEX' ELSE N'OBJECT' END FROM @Renames ORDER BY Seq;
OPEN renames;
FETCH NEXT FROM renames INTO @ObjName, @NewName, @ObjType;
WHILE @@FETCH_STATUS = 0
BEGIN
    EXEC sys.sp_rename @objname = @ObjName, @newname = @NewName, @objtype = @ObjType;
    SET @Done += 1;
    FETCH NEXT FROM renames INTO @ObjName, @NewName, @ObjType;
END
CLOSE renames;
DEALLOCATE renames;

-- Geçiş için eski adlar, yalnız bu çalıştırmada adı değişen tablolara: yeni API yayınlanınca
-- DropHubOrderTrackingSynonyms.sql siler; script sonradan yeniden çalışırsa geri gelmezler.
DECLARE @Sql NVARCHAR(MAX) = N'';
SELECT @Sql += N'CREATE SYNONYM dbo.' + QUOTENAME(t.OldName) + N' FOR dbo.' + QUOTENAME(t.NewName) + N';' + CHAR(10)
FROM @Tables t
JOIN @Renames r ON r.Kind = N'TABLE' AND r.NewName = t.NewName
WHERE OBJECT_ID(N'dbo.' + QUOTENAME(t.OldName)) IS NULL;
EXEC sys.sp_executesql @Sql;

COMMIT TRANSACTION;

SELECT @Done AS RenamedObjects,
       (SELECT COUNT(*) FROM @Tables t WHERE OBJECT_ID(N'dbo.' + QUOTENAME(t.NewName), N'U') IS NOT NULL) AS TablesWithNewName,
       (SELECT COUNT(*) FROM sys.synonyms s JOIN @Tables t ON t.OldName = s.name) AS BridgeSynonyms;
