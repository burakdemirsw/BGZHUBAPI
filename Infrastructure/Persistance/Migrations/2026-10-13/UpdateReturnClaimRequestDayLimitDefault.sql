/*
    UpdateReturnClaimRequestDayLimitDefault.sql

    Iade talebi acilabilecek sure (return_claim_request_day_limit) varsayilanini 15 gunden 30 gune cikarir.
    Yalnizca tanimin DefaultValue'su guncellenir; sirketin kendi girdigi deger (dbo.CompanySettings) korunur.
    Ayari hic ozellestirmemis sirketler otomatik olarak 30 gune gecer.

    Idempotenttir, tekrar calistirilabilir.
*/

SET NOCOUNT ON;
GO

UPDATE dbo.CompanySettingDefinitions
SET DefaultValue = N'30',
    UpdatedDate = SYSUTCDATETIME()
WHERE [Key] = N'return_claim_request_day_limit'
  AND DefaultValue <> N'30';
GO
