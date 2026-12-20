-- Carinin faturaları tutar ve PDF bağlantısıyla, yeniden eskiye. Her fatura tek satırdır. Sayfalı.
-- NetLineTotal faturanın satır toplamıdır (eski sürüm her farklı satır tutarı için ayrı satır döndürüyordu).
--#tool get_invoice_by_customerCode
--#description Carinin faturaları tutar ve depo bilgisiyle, yeniden eskiye; fatura başına bir satır. Satırlar: get_invoice_lines.
--#param CurrAccCode: Cari kodu (müşteri, mağaza ya da tedarikçi)
--#returns InvoiceNumber, EInvoiceNumber, InvoiceDate, InvoiceTime, CurrAccCode, CustomerName, OfficeCode, WarehouseCode, NetLineTotal:number, InvoiceUrl
CREATE OR ALTER PROCEDURE [dbo].[ai_get_invoice_by_customerCode]
    @CurrAccCode NVARCHAR(255),
    @Page NVARCHAR(10) = NULL,
    @PageSize NVARCHAR(10) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @Skip INT, @Take INT;
    SELECT @Skip = SkipRows, @Take = TakeRows FROM dbo.ai_fn_paging(@Page, @PageSize);

    WITH Result
    AS (SELECT i.InvoiceHeaderID,
               i.InvoiceNumber,
               i.EInvoiceNumber,
               i.InvoiceDate,
               i.InvoiceTime,
               i.CurrAccTypeCode,
               i.CurrAccCode,
               i.OfficeCode,
               i.WarehouseCode,
               NetLineTotal = SUM(i.Loc_NetAmount)
        FROM AllInvoices AS i
        WHERE i.CurrAccCode = @CurrAccCode
        GROUP BY i.InvoiceHeaderID,
                 i.InvoiceNumber,
                 i.EInvoiceNumber,
                 i.InvoiceDate,
                 i.InvoiceTime,
                 i.CurrAccTypeCode,
                 i.CurrAccCode,
                 i.OfficeCode,
                 i.WarehouseCode)
    SELECT r.InvoiceNumber,
           r.EInvoiceNumber,
           r.InvoiceDate,
           r.InvoiceTime,
           r.CurrAccCode,
           CustomerName = ISNULL(d.CurrAccDescription, ''),
           r.OfficeCode,
           r.WarehouseCode,
           r.NetLineTotal,
           InvoiceUrl = 'https://api.doganedonusum.com/v1/earchives/external/uuid/'
                        + CAST(r.InvoiceHeaderID AS NVARCHAR(50)) + '/PDF',
           TotalCount = COUNT(*) OVER (),
           TotalPages = CAST(CEILING(COUNT(*) OVER () * 1.0 / @Take) AS INT)
    FROM Result AS r
        LEFT JOIN cdCurrAccDesc AS d WITH (NOLOCK)
            ON d.CurrAccTypeCode = r.CurrAccTypeCode
               AND d.CurrAccCode = r.CurrAccCode
               AND d.LangCode = 'TR'
    ORDER BY r.InvoiceDate DESC,
             r.InvoiceTime DESC,
             r.InvoiceNumber DESC
    OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;
END;
GO
