-- Telefon ya da e-postanın bir parçasından cari bulur (boşluklar yok sayılır). Sayfalı.
--#tool get_customer_from_communication_address
--#description Telefon ya da e-postadan müşteriyi bulur. Çıkan CurrAccCode ile siparişlere ve faturalara geçilir.
--#param commAddress: Telefon numarası ya da e-posta
--#returns CurrAccDescription, CurrAccCode, CommAddress
CREATE OR ALTER PROCEDURE [dbo].[ai_get_customer_from_communication_address]
    @commAddress NVARCHAR(255),
    @Page NVARCHAR(10) = NULL,
    @PageSize NVARCHAR(10) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @Skip INT, @Take INT;
    SELECT @Skip = SkipRows, @Take = TakeRows FROM dbo.ai_fn_paging(@Page, @PageSize);

    WITH Result
    AS (SELECT DISTINCT
               d.CurrAccDescription,
               comm.CurrAccCode,
               comm.CommAddress
        FROM prCurrAccCommunication AS comm WITH (NOLOCK)
            LEFT JOIN cdCurrAccDesc AS d WITH (NOLOCK)
                ON d.CurrAccTypeCode = comm.CurrAccTypeCode
                   AND d.CurrAccCode = comm.CurrAccCode
                   AND d.LangCode = 'TR'
        WHERE comm.CommAddress LIKE '%' + REPLACE(@commAddress, ' ', '') + '%')
    SELECT r.CurrAccDescription,
           r.CurrAccCode,
           r.CommAddress,
           TotalCount = COUNT(*) OVER (),
           TotalPages = CAST(CEILING(COUNT(*) OVER () * 1.0 / @Take) AS INT)
    FROM Result AS r
    ORDER BY r.CurrAccDescription,
             r.CurrAccCode,
             r.CommAddress
    OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;
END;
GO
