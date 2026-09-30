/*
    dbo.WmsReturnClaimLines: urun kodu artik sitenin kodudur.

      - SourceItemCode kolonu kaldirilir; kod dogrudan ItemCode'a yazilir.
        (Sitenin birlesik tedarikci kodu NEBIMV3|EH-6023|017|M ise urun/renk/beden koduna ayristirilir:
         ItemCode = EH-6023, ColorCode = 017, ItemDim1Code = M.)
      - UsedBarcode -> Barcode olarak yeniden adlandirilir.
      - OrderLineId kolonu ve WmsOrderLines FK'si kaldirilir (talep siparis satirina bag tutmaz).
      - ItemCode / ColorCode / ItemDim1Code katalog FK'leri dusurulur: talebi musteri acar, urun WMS'e
        henuz aktarilmamis olabilir; FK kalirsa sitenin kodu yazilamaz.

    Kurulu veritabani icin calistirilir (yeni kurulumda CreateWmsDatabase.sql zaten bu sekilde kurar).
    Script tekrar calistirilabilir.
*/
USE BgzHub;
GO

SET NOCOUNT ON;

IF OBJECT_ID(N'dbo.WmsReturnClaimLines', N'U') IS NULL
BEGIN
    RAISERROR(N'dbo.WmsReturnClaimLines yok; once Wms/2026-09-29 script''leri calistirilmali.', 16, 1);
    SET NOEXEC ON;
END
GO

-- Katalog ve siparis satiri FK'leri.
IF OBJECT_ID(N'dbo.FK_WmsReturnClaimLines_Items', N'F') IS NOT NULL
    ALTER TABLE dbo.WmsReturnClaimLines DROP CONSTRAINT FK_WmsReturnClaimLines_Items;
GO

IF OBJECT_ID(N'dbo.FK_WmsReturnClaimLines_Color', N'F') IS NOT NULL
    ALTER TABLE dbo.WmsReturnClaimLines DROP CONSTRAINT FK_WmsReturnClaimLines_Color;
GO

IF OBJECT_ID(N'dbo.FK_WmsReturnClaimLines_ItemDim1', N'F') IS NOT NULL
    ALTER TABLE dbo.WmsReturnClaimLines DROP CONSTRAINT FK_WmsReturnClaimLines_ItemDim1;
GO

IF OBJECT_ID(N'dbo.FK_WmsReturnClaimLines_OrderLines', N'F') IS NOT NULL
    ALTER TABLE dbo.WmsReturnClaimLines DROP CONSTRAINT FK_WmsReturnClaimLines_OrderLines;
GO

-- Sitenin kodu ItemCode'a tasinir (ItemCode bos kalmis satirlar icin).
IF COL_LENGTH(N'dbo.WmsReturnClaimLines', N'SourceItemCode') IS NOT NULL
BEGIN
    UPDATE dbo.WmsReturnClaimLines
    SET ItemCode = SourceItemCode
    WHERE ItemCode IS NULL
      AND SourceItemCode IS NOT NULL;

    ALTER TABLE dbo.WmsReturnClaimLines DROP COLUMN SourceItemCode;
END
GO

IF COL_LENGTH(N'dbo.WmsReturnClaimLines', N'OrderLineId') IS NOT NULL
BEGIN
    IF EXISTS (SELECT 1 FROM sys.indexes
               WHERE object_id = OBJECT_ID(N'dbo.WmsReturnClaimLines')
                 AND name = N'IX_WmsReturnClaimLines_OrderLine')
        DROP INDEX IX_WmsReturnClaimLines_OrderLine ON dbo.WmsReturnClaimLines;

    ALTER TABLE dbo.WmsReturnClaimLines DROP COLUMN OrderLineId;
END
GO

IF COL_LENGTH(N'dbo.WmsReturnClaimLines', N'UsedBarcode') IS NOT NULL
   AND COL_LENGTH(N'dbo.WmsReturnClaimLines', N'Barcode') IS NULL
    EXEC sp_rename N'dbo.WmsReturnClaimLines.UsedBarcode', N'Barcode', N'COLUMN';
GO

-- Iade talebi satirinda kabul/red adedi tutulmaz: satir musterinin talep ettigi adedi tasir,
-- karar belge basliginda verilir (StatusCode 4 Kabul / 5 Red). Kolonlarin DEFAULT kisiti once dusurulur.
DECLARE @DropDefaults NVARCHAR(MAX) = N'';

SELECT @DropDefaults = @DropDefaults
     + N'ALTER TABLE dbo.WmsReturnClaimLines DROP CONSTRAINT ' + QUOTENAME(dc.name) + N';'
FROM sys.default_constraints AS dc
JOIN sys.columns AS c ON c.object_id = dc.parent_object_id AND c.column_id = dc.parent_column_id
WHERE dc.parent_object_id = OBJECT_ID(N'dbo.WmsReturnClaimLines')
  AND c.name IN (N'AcceptedQuantity', N'RejectedQuantity');

IF @DropDefaults <> N''
    EXEC sp_executesql @DropDefaults;
GO

IF COL_LENGTH(N'dbo.WmsReturnClaimLines', N'AcceptedQuantity') IS NOT NULL
    ALTER TABLE dbo.WmsReturnClaimLines DROP COLUMN AcceptedQuantity;
GO

IF COL_LENGTH(N'dbo.WmsReturnClaimLines', N'RejectedQuantity') IS NOT NULL
    ALTER TABLE dbo.WmsReturnClaimLines DROP COLUMN RejectedQuantity;
GO

-- Satirda durum tutulmaz: talep tek parca sonuclanir, durum belge basligindadir.
IF OBJECT_ID(N'dbo.FK_WmsReturnClaimLines_Status', N'F') IS NOT NULL
    ALTER TABLE dbo.WmsReturnClaimLines DROP CONSTRAINT FK_WmsReturnClaimLines_Status;
GO

DECLARE @DropStatusDefault NVARCHAR(MAX) = N'';

SELECT @DropStatusDefault = @DropStatusDefault
     + N'ALTER TABLE dbo.WmsReturnClaimLines DROP CONSTRAINT ' + QUOTENAME(dc.name) + N';'
FROM sys.default_constraints AS dc
JOIN sys.columns AS c ON c.object_id = dc.parent_object_id AND c.column_id = dc.parent_column_id
WHERE dc.parent_object_id = OBJECT_ID(N'dbo.WmsReturnClaimLines')
  AND c.name = N'StatusCode';

IF @DropStatusDefault <> N''
    EXEC sp_executesql @DropStatusDefault;
GO

IF COL_LENGTH(N'dbo.WmsReturnClaimLines', N'StatusCode') IS NOT NULL
    ALTER TABLE dbo.WmsReturnClaimLines DROP COLUMN StatusCode;
GO

-- Sitenin ham iade sebebi tutulmaz: sebep kod tablosundan (WmsReturnClaimReasons) gelir.
IF COL_LENGTH(N'dbo.WmsReturnClaimLines', N'SourceReason') IS NOT NULL
    ALTER TABLE dbo.WmsReturnClaimLines DROP COLUMN SourceReason;
GO

-- Satirda musteri notu tutulmaz: not talep basligindadir (WmsReturnClaims.CustomerNote).
IF COL_LENGTH(N'dbo.WmsReturnClaimLines', N'CustomerNote') IS NOT NULL
    ALTER TABLE dbo.WmsReturnClaimLines DROP COLUMN CustomerNote;
GO

SET NOEXEC OFF;
GO
