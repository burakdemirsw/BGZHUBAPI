-- İç işlem tipleri (sayım, transfer, sarf...). Sayfalı.
-- Çıkan InnerProcessCode: ai_get_inner_list_by_innerprocesscode_startdate_enddate
--#tool list_all_inner_process_description
--#description Depo iç işlem tiplerinin kod ve adları (sayım, transfer vb.).
--#returns InnerProcessCode, InnerProcessDescription
CREATE OR ALTER PROCEDURE [dbo].[ai_list_all_inner_process_description]
    @Page NVARCHAR(10) = NULL,
    @PageSize NVARCHAR(10) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @Skip INT, @Take INT;
    SELECT @Skip = SkipRows, @Take = TakeRows FROM dbo.ai_fn_paging(@Page, @PageSize);

    WITH Result
    AS (SELECT DISTINCT
               InnerProcessCode,
               InnerProcessDescription
        FROM bsInnerProcessDesc WITH (NOLOCK)
        WHERE LangCode = 'TR'
              AND InnerProcessCode IN ( 'c', 'co', 'cı', 'oc', 'sa', 'wt' ))
    SELECT r.*,
           TotalCount = COUNT(*) OVER (),
           TotalPages = CAST(CEILING(COUNT(*) OVER () * 1.0 / @Take) AS INT)
    FROM Result AS r
    ORDER BY r.InnerProcessCode
    OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;
END;
GO
