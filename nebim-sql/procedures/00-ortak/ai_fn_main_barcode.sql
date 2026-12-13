-- Varyantın (ürün + renk + beden) ana barkodu.
-- Barkod tipi ZTMSG_ShelfTrackingInfos.BarcodeTypeCode'dan okunur; tip koda yazılmaz (ESRA'da EAN13). Raf takip tablosu
-- olmayan müşteride EAN barkodu, o da yoksa ilk barkod alınır.
CREATE OR ALTER FUNCTION [dbo].[ai_fn_main_barcode]
(
    @ItemTypeCode TINYINT,
    @ItemCode NVARCHAR(30),
    @ColorCode NVARCHAR(10),
    @ItemDim1Code NVARCHAR(10)
)
RETURNS TABLE
AS
RETURN
(
--#if ZTMSG_ShelfTrackingInfos
    SELECT Barcode = MAX(b.Barcode)
    FROM prItemBarcode AS b WITH (NOLOCK)
    WHERE b.ItemTypeCode = @ItemTypeCode
          AND b.ItemCode = @ItemCode
          AND b.ColorCode = @ColorCode
          AND b.ItemDim1Code = @ItemDim1Code
          AND b.BarcodeTypeCode = (SELECT TOP 1 i.BarcodeTypeCode FROM ZTMSG_ShelfTrackingInfos AS i WITH (NOLOCK))
--#else
--@     SELECT Barcode =
--@     (
--@         SELECT TOP (1) b.Barcode
--@         FROM prItemBarcode AS b WITH (NOLOCK)
--@         WHERE b.ItemTypeCode = @ItemTypeCode
--@               AND b.ItemCode = @ItemCode
--@               AND b.ColorCode = @ColorCode
--@               AND b.ItemDim1Code = @ItemDim1Code
--@         ORDER BY CASE WHEN b.BarcodeTypeCode LIKE 'EAN%' THEN 0 ELSE 1 END, b.BarcodeTypeCode, b.Barcode DESC
--@     )
--#end
);
GO
