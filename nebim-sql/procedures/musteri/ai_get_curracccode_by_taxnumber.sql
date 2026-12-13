-- Vergi numarasından cari kodu (tek kayıt).
CREATE OR ALTER PROCEDURE [dbo].[ai_get_curracccode_by_taxnumber] @TaxNumber NVARCHAR(255)
AS
BEGIN
    SET NOCOUNT ON;

    select top 1 CurrAccCode,
           CurrAccDescription,
           TaxNumber
    from CurrAcc('TR')
    where TaxNumber = @TaxNumber
END
GO
