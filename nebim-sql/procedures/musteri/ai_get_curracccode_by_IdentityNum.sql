-- TC kimlik numarasından cari kodu (tek kayıt).
CREATE OR ALTER PROCEDURE [dbo].[ai_get_curracccode_by_IdentityNum] @IdentityNum NVARCHAR(255)
AS
BEGIN
    SET NOCOUNT ON;

    select top 1  CurrAccCode,
           CurrAccDescription,
           TaxNumber
    from CurrAcc('TR')
    where IdentityNum = @IdentityNum
END
GO
