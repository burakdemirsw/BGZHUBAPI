/*
    dbo.WmsReturnClaimCargos.WarehouseCode kolonunu kaldırır.

    İade gönderisinde gönderici tarafı kargo firmasına şirketin müşteri numarasıyla
    (dbo.WmsReturnClaimCargoCompanies.CustomerNo) bildirilir; depo adresi istenmez.
    Bu yüzden gönderi belgesinde depo bilgisi tutulmaz.

    Önkoşul: AddWmsReturnClaimCargos.sql çalıştırılmış olmalı.
    Script tekrar çalıştırılabilir.
*/
USE NebimAI;
GO

SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON;
GO

IF OBJECT_ID(N'dbo.WmsReturnClaimCargos', N'U') IS NULL
BEGIN
    RAISERROR(N'dbo.WmsReturnClaimCargos yok; once AddWmsReturnClaimCargos.sql calistirilmali.', 16, 1);
    SET NOEXEC ON;
END
GO

IF OBJECT_ID(N'dbo.FK_WmsReturnClaimCargos_Warehouses', N'F') IS NOT NULL
    ALTER TABLE dbo.WmsReturnClaimCargos DROP CONSTRAINT FK_WmsReturnClaimCargos_Warehouses;
GO

IF COL_LENGTH(N'dbo.WmsReturnClaimCargos', N'WarehouseCode') IS NOT NULL
    ALTER TABLE dbo.WmsReturnClaimCargos DROP COLUMN WarehouseCode;
GO

SET NOEXEC OFF;
GO
