-- Carinin adresleri (adres tipi, ilçe, il, ülke). Sayfalı.
--#tool get_customer_addresses_by_curracccode
--#description Carinin adresleri (ilçe, il, ülke).
--#param CurrAccCode: Cari kodu (müşteri, mağaza ya da tedarikçi)
--#returns CurrAccCode, CurrAccDescription, AddressTypeDescription, DistrictDescription, CityDescription, StateDescription, CountryDescription
CREATE OR ALTER PROCEDURE [dbo].[ai_get_customer_addresses_by_curracccode]
    @CurrAccCode NVARCHAR(255),
    @Page NVARCHAR(10) = NULL,
    @PageSize NVARCHAR(10) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @Skip INT, @Take INT;
    SELECT @Skip = SkipRows, @Take = TakeRows FROM dbo.ai_fn_paging(@Page, @PageSize);

    WITH Result
    AS (SELECT DISTINCT
               c.CurrAccCode,
               c.CurrAccDescription,
               a.AddressTypeDescription,
               a.DistrictDescription,
               a.CityDescription,
               a.StateDescription,
               a.CountryDescription
        FROM CurrAccPostalAddress('TR') AS a
            INNER JOIN CurrAcc('TR') AS c
                ON c.CurrAccTypeCode = a.CurrAccTypeCode
                   AND c.CurrAccCode = a.CurrAccCode
        WHERE a.CurrAccCode = @CurrAccCode)
    SELECT r.*,
           TotalCount = COUNT(*) OVER (),
           TotalPages = CAST(CEILING(COUNT(*) OVER () * 1.0 / @Take) AS INT)
    FROM Result AS r
    ORDER BY r.AddressTypeDescription,
             r.CityDescription,
             r.DistrictDescription
    OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;
END;
GO
