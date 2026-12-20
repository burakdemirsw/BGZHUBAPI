-- Müşteri / cari adından cari kodu arar (boşluk ve büyük-küçük harf fark etmez). Sayfalı.
-- Çıkan CurrAccCode: ai_get_ordernumber_by_curacccode, ai_get_invoice_by_customerCode, ai_get_shipments
--#tool customer_by_customerName
--#description Müşteri / cari adından cari kodunu bulur (adın bir parçası yeter). Çıkan CurrAccCode ile siparişlere, faturalara ve adreslere geçilir.
--#param CustomerName: Müşteri / cari adı ya da bir parçası
--#returns CurrAccCode, CustomerName, CommAddress
CREATE OR ALTER PROCEDURE [dbo].[ai_customer_by_customerName]
    @CustomerName NVARCHAR(255),
    @Page NVARCHAR(10) = NULL,
    @PageSize NVARCHAR(10) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @Skip INT, @Take INT;
    SELECT @Skip = SkipRows, @Take = TakeRows FROM dbo.ai_fn_paging(@Page, @PageSize);

    WITH Result
    AS (SELECT DISTINCT
               CurrAccCode = ca.CurrAccCode,
               CustomerName = d.CurrAccDescription,
               CommAddress = comm.CommAddress
        FROM cdCurrAcc AS ca WITH (NOLOCK)
            INNER JOIN cdCurrAccDesc AS d WITH (NOLOCK)
                ON d.CurrAccTypeCode = ca.CurrAccTypeCode
                   AND d.CurrAccCode = ca.CurrAccCode
                   AND d.LangCode = 'TR'
            LEFT JOIN prCurrAccCommunication AS comm WITH (NOLOCK)
                ON comm.CurrAccTypeCode = ca.CurrAccTypeCode
                   AND comm.CurrAccCode = ca.CurrAccCode
                   AND comm.CommAddress LIKE '%@%'
        WHERE REPLACE(LOWER(d.CurrAccDescription COLLATE Latin1_General_CI_AI), ' ', '')
              LIKE '%' + REPLACE(LOWER(@CustomerName COLLATE Latin1_General_CI_AI), ' ', '') + '%')
    SELECT r.CurrAccCode,
           r.CustomerName,
           r.CommAddress,
           TotalCount = COUNT(*) OVER (),
           TotalPages = CAST(CEILING(COUNT(*) OVER () * 1.0 / @Take) AS INT)
    FROM Result AS r
    ORDER BY r.CustomerName,
             r.CurrAccCode,
             r.CommAddress
    OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;
END;
GO
