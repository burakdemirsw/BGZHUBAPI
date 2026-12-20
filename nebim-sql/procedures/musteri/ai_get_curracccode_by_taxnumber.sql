-- Vergi numarasından cari kodu (tek kayıt).
--#tool get_curracccode_by_taxnumber
--#description Vergi numarasından cari kodunu bulur.
--#param TaxNumber: Vergi numarası
--#returns CurrAccCode, CurrAccDescription, TaxNumber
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
