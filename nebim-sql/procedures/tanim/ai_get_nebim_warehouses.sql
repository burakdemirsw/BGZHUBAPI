-- Depo tanımları (ofis ve mağaza bilgisiyle). Sayfalı. Çıkan WarehouseCode stok SP'lerinde filtredir.
--#tool warehouse_list
--#description Depo tanımları: depo kodu, adı, bağlı ofis ve mağaza.
--#returns IsOfficeWarehouse:boolean, StoreDescription, StoreCode, WarehouseCode, WarehouseDescription, OfficeCode, OfficeDescription
CREATE OR ALTER PROCEDURE [dbo].[ai_get_nebim_warehouses]
    @Page NVARCHAR(10) = NULL,
    @PageSize NVARCHAR(10) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @Skip INT, @Take INT;
    SELECT @Skip = SkipRows, @Take = TakeRows FROM dbo.ai_fn_paging(@Page, @PageSize);

    SELECT IsOfficeWarehouse = CASE WHEN w.CurrAccCode = '' THEN CAST(0 AS BIT) ELSE CAST(1 AS BIT) END,
           StoreDescription = cd.CurrAccDescription,
           StoreCode = w.CurrAccCode,
           WarehouseCode = w.WarehouseCode,
           WarehouseDescription = wd.WarehouseDescription,
           OfficeCode = w.OfficeCode,
           OfficeDescription = od.OfficeDescription,
           TotalCount = COUNT(*) OVER (),
           TotalPages = CAST(CEILING(COUNT(*) OVER () * 1.0 / @Take) AS INT)
    FROM cdWarehouse AS w WITH (NOLOCK)
        LEFT JOIN cdWarehouseDesc AS wd WITH (NOLOCK)
            ON wd.WarehouseCode = w.WarehouseCode
               AND wd.LangCode = 'TR'
        LEFT JOIN cdCurrAccDesc AS cd WITH (NOLOCK)
            ON cd.CurrAccTypeCode = w.CurrAccTypeCode
               AND cd.CurrAccCode = w.CurrAccCode
               AND cd.LangCode = 'TR'
        LEFT JOIN cdOfficeDesc AS od WITH (NOLOCK)
            ON od.OfficeCode = w.OfficeCode
               AND od.LangCode = 'TR'
    ORDER BY w.OfficeCode,
             w.WarehouseCode
    OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;
END;
GO
