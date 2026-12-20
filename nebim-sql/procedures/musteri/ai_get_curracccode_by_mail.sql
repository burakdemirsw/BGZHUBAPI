-- E-posta adresinden cari kodu (tek kayıt).
--#tool get_curracccode_by_mail
--#description E-posta adresinden cari kodunu bulur.
--#param Email: E-posta adresi
--#returns CurrAccCode, CustomerName, Email
CREATE OR ALTER PROCEDURE [dbo].[ai_get_curracccode_by_mail] @Email NVARCHAR(255)
AS
BEGIN
    SET NOCOUNT ON;

    SELECT top 1  ca.CurrAccCode,
           d.CurrAccDescription AS CustomerName,
           Email = comm.CommAddress
    FROM cdCurrAcc ca WITH (NOLOCK)
        INNER JOIN cdCurrAccDesc d WITH (NOLOCK)
            ON d.CurrAccCode = ca.CurrAccCode
               AND d.LangCode = 'TR'
        INNER JOIN prCurrAccCommunication comm WITH (NOLOCK)
            ON comm.CurrAccCode = ca.CurrAccCode
               AND comm.CommunicationTypeCode = 3
    WHERE LOWER(LTRIM(RTRIM(comm.CommAddress))) = LOWER(LTRIM(RTRIM(@Email)))
    ORDER BY d.CurrAccDescription,
             ca.CurrAccCode;
END
GO
