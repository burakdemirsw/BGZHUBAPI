/*
    RenameHubOrderTrackingTables.sql'in 3. adımı: öneksiz adları kullanan API yayınlandıktan HEMEN SONRA çalışır.
      - Geçiş için bırakılan eski adları (SYNONYM dbo.WmsReturnClaims → dbo.ReturnClaims …) siler.
      - Sipariş gönderilerinin kargo numarası sayacını (SEQUENCE) öneksiz adına taşır:
        dbo.WmsOrderShipmentReferenceNumbers → dbo.OrderShipmentReferenceNumbers. Sayaç eş adla taşınamadığı için yayından
        önce değil sonra değişir; arada (yayın ile bu script arası) sipariş gönderisi açılamaz, iade gönderisi etkilenmez.
    Yalnız öneksiz tabloyu gösteren eş adı siler. Tekrar çalıştırılabilir.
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

-- 1. adım yapılmadıysa (ya da geri alındıysa) eski API hâlâ önekli adları ve sayacı kullanıyor: dokunma.
IF EXISTS (SELECT 1 FROM @Tables t WHERE OBJECT_ID(N'dbo.' + QUOTENAME(t.OldName), N'U') IS NOT NULL
                                      OR OBJECT_ID(N'dbo.' + QUOTENAME(t.NewName), N'U') IS NULL)
    THROW 50003, N'Önce RenameHubOrderTrackingTables.sql çalışmalı; hiçbir şey değiştirilmedi.', 1;

DECLARE @Sql NVARCHAR(MAX) = N'';
SELECT @Sql += N'DROP SYNONYM dbo.' + QUOTENAME(s.name) + N';' + CHAR(10)
FROM sys.synonyms s
JOIN @Tables t ON t.OldName = s.name
WHERE s.schema_id = SCHEMA_ID(N'dbo')
  AND OBJECT_ID(s.base_object_name) = OBJECT_ID(N'dbo.' + QUOTENAME(t.NewName), N'U');

BEGIN TRANSACTION;

EXEC sys.sp_executesql @Sql;

IF OBJECT_ID(N'dbo.WmsOrderShipmentReferenceNumbers', N'SO') IS NOT NULL
   AND OBJECT_ID(N'dbo.OrderShipmentReferenceNumbers') IS NULL
    EXEC sys.sp_rename @objname = N'dbo.WmsOrderShipmentReferenceNumbers', @newname = N'OrderShipmentReferenceNumbers',
                       @objtype = N'OBJECT';

COMMIT TRANSACTION;

SELECT (SELECT COUNT(*) FROM sys.synonyms s JOIN @Tables t ON t.OldName = s.name) AS RemainingSynonyms,
       CASE WHEN OBJECT_ID(N'dbo.OrderShipmentReferenceNumbers', N'SO') IS NOT NULL THEN 1 ELSE 0 END AS SequenceRenamed,
       (SELECT COUNT(*) FROM sys.objects WHERE name LIKE N'Wms%' AND schema_id = SCHEMA_ID(N'dbo')) AS RemainingWmsObjects;
