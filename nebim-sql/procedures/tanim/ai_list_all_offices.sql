-- Ofis listesi. Sayfalı.
--#tool list_all_offices
--#description Ofis tanımlarının listesi.
--#returns OfficeCode, OfficeDescription
CREATE OR ALTER PROCEDURE [dbo].[ai_list_all_offices]
    @Page NVARCHAR(10) = NULL,
    @PageSize NVARCHAR(10) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @Skip INT, @Take INT;
    SELECT @Skip = SkipRows, @Take = TakeRows FROM dbo.ai_fn_paging(@Page, @PageSize);

    WITH Result
    AS (SELECT DISTINCT
               d.OfficeCode,
               d.OfficeDescription
        FROM cdOffice AS o WITH (NOLOCK)
            INNER JOIN cdOfficeDesc AS d WITH (NOLOCK)
                ON d.OfficeCode = o.OfficeCode
                   AND d.LangCode = 'TR')
    SELECT r.*,
           TotalCount = COUNT(*) OVER (),
           TotalPages = CAST(CEILING(COUNT(*) OVER () * 1.0 / @Take) AS INT)
    FROM Result AS r
    ORDER BY r.OfficeCode
    OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;
END;
GO
