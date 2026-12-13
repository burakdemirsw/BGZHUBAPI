-- Sayfalama değerlerini çözer: bütün listeleme SP'leri @Page / @PageSize'ı buradan okur.
-- Boş, hatalı ya da 0 gelen sayfa 1 sayılır. Sayfa boyu varsayılan 50, en fazla 100'dür.
-- Parametreler metindir: Nebim Integrator (RunProc) bütün değerleri metin, boş değeri '' olarak gönderir.
CREATE OR ALTER FUNCTION [dbo].[ai_fn_paging]
(
    @Page NVARCHAR(10),
    @PageSize NVARCHAR(10)
)
RETURNS TABLE
AS
RETURN
(
    SELECT p.PageNo,
           p.TakeRows,
           SkipRows = (p.PageNo - 1) * p.TakeRows
    FROM
    (
        SELECT PageNo = CASE
                            WHEN TRY_CONVERT(INT, @Page) BETWEEN 1 AND 1000000 THEN TRY_CONVERT(INT, @Page)
                            ELSE 1
                        END,
               TakeRows = CASE
                              WHEN TRY_CONVERT(INT, @PageSize) BETWEEN 1 AND 100 THEN TRY_CONVERT(INT, @PageSize)
                              WHEN TRY_CONVERT(INT, @PageSize) > 100 THEN 100
                              ELSE 50
                          END
    ) AS p
);
GO
