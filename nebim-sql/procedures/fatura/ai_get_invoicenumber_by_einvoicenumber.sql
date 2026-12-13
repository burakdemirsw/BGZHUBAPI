-- E-fatura numarasından Nebim fatura numarası (tek kayıt).
CREATE OR ALTER PROCEDURE [dbo].[ai_get_invoicenumber_by_einvoicenumber] @EInvoiceNumber NVARCHAR(255)
AS
BEGIN
    SET NOCOUNT ON;

    select top 1
        InvoiceDate,
        InvoiceTime,
        InvoiceNumber,
        EInvoiceNumber,
        CurrAccCode
    from trInvoiceHeader
    where EInvoiceNumber = @EInvoiceNumber
END
GO
