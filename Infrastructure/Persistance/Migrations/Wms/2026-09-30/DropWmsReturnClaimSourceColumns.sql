/*
    dbo.WmsReturnClaims: siteden senkron alanlari kaldirilir.

      - CompanyExtensionId  (mağaza/hesap bagi; sağlayıcı ExtensionCode ile yeterince belirli)
      - ExternalClaimId     (sitede acilan iade kimligi; talep bizde acilir) + ona dayanan
                             UQ_WmsReturnClaims_Source filtreli tekil indeksi
      - PayloadHash         (sitenin ham cevabinin SHA-256'si)

    Kolonlarin DEFAULT kisiti varsa once dusurulur. dbo.WmsClaims (pazaryeri iadesi) tablosuna
    dokunulmaz; oradaki ayni adli kolonlar yerinde kalir.

    Kurulu veritabani icin calistirilir (yeni kurulumda CreateWmsDatabase.sql zaten bu sekilde kurar).
    Script tekrar calistirilabilir.
*/
USE BgzHub;
GO

SET NOCOUNT ON;

IF OBJECT_ID(N'dbo.WmsReturnClaims', N'U') IS NULL
BEGIN
    RAISERROR(N'dbo.WmsReturnClaims yok; once Wms/2026-09-29 script''leri calistirilmali.', 16, 1);
    SET NOEXEC ON;
END
GO

IF EXISTS (SELECT 1 FROM sys.indexes
           WHERE object_id = OBJECT_ID(N'dbo.WmsReturnClaims')
             AND name = N'UQ_WmsReturnClaims_Source')
    DROP INDEX UQ_WmsReturnClaims_Source ON dbo.WmsReturnClaims;
GO

DECLARE @DropDefaults NVARCHAR(MAX) = N'';

SELECT @DropDefaults = @DropDefaults
     + N'ALTER TABLE dbo.WmsReturnClaims DROP CONSTRAINT ' + QUOTENAME(dc.name) + N';'
FROM sys.default_constraints AS dc
JOIN sys.columns AS c ON c.object_id = dc.parent_object_id AND c.column_id = dc.parent_column_id
WHERE dc.parent_object_id = OBJECT_ID(N'dbo.WmsReturnClaims')
  AND c.name IN (N'CompanyExtensionId', N'ExternalClaimId', N'PayloadHash');

IF @DropDefaults <> N''
    EXEC sp_executesql @DropDefaults;
GO

IF COL_LENGTH(N'dbo.WmsReturnClaims', N'CompanyExtensionId') IS NOT NULL
    ALTER TABLE dbo.WmsReturnClaims DROP COLUMN CompanyExtensionId;
GO

IF COL_LENGTH(N'dbo.WmsReturnClaims', N'ExternalClaimId') IS NOT NULL
    ALTER TABLE dbo.WmsReturnClaims DROP COLUMN ExternalClaimId;
GO

IF COL_LENGTH(N'dbo.WmsReturnClaims', N'PayloadHash') IS NOT NULL
    ALTER TABLE dbo.WmsReturnClaims DROP COLUMN PayloadHash;
GO

SET NOEXEC OFF;
GO
