-- TC kimlik numarasından cari kodu (tek kayıt).
--#tool get_curracccode_by_IdentityNum
--#description T.C. kimlik numarasından cari kodunu bulur.
--#param IdentityNum: T.C. kimlik numarası
--#returns CurrAccCode, CurrAccDescription, TaxNumber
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
