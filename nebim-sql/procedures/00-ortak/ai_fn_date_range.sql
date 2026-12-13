-- Metin gelen tarih aralığını DATE'e çevirir (2026-12-01, 2026-12-01T00:00:00, 01.12.2026).
-- Boş ya da çözülemeyen tarih NULL döner; zorunlu olup olmadığına çağıran SP karar verir.
CREATE OR ALTER FUNCTION [dbo].[ai_fn_date_range]
(
    @StartDate NVARCHAR(40),
    @EndDate NVARCHAR(40)
)
RETURNS TABLE
AS
RETURN
(
    SELECT StartDate = COALESCE(TRY_CONVERT(DATE, NULLIF(LEFT(LTRIM(@StartDate), 10), ''), 23),
                                TRY_CONVERT(DATE, NULLIF(LEFT(LTRIM(@StartDate), 10), ''), 104)),
           EndDate = COALESCE(TRY_CONVERT(DATE, NULLIF(LEFT(LTRIM(@EndDate), 10), ''), 23),
                              TRY_CONVERT(DATE, NULLIF(LEFT(LTRIM(@EndDate), 10), ''), 104))
);
GO
