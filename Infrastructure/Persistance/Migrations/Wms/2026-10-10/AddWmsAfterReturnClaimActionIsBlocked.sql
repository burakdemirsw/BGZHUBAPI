/*
    WmsAfterReturnClaimActions: secenegi musteriye sunmayi birakmak icin IsBlocked bayragi.

    Secenek silinemez (gecmis iade belgeleri ActionCode'a FK verir); kullanimdan kaldirmak
    icin IsBlocked = 1 yazilir. Iade ekrani yalnizca IsBlocked = 0 olan secenekleri listeler,
    belge detayinda kodun aciklamasi engellenmis olsa da okunmaya devam eder.

    Kurulu veritabani icin calistirilir (yeni kurulumda CreateWmsDatabase.sql zaten icerir).
    Script tekrar calistirilabilir.
*/
USE BgzHub;
GO

SET NOCOUNT ON;

IF OBJECT_ID(N'dbo.WmsAfterReturnClaimActions', N'U') IS NULL
BEGIN
    RAISERROR(N'dbo.WmsAfterReturnClaimActions yok; once Wms/2026-09-29/AddWmsAfterReturnClaimActions.sql calistirilmali.', 16, 1);
    SET NOEXEC ON;
END
GO

IF COL_LENGTH(N'dbo.WmsAfterReturnClaimActions', N'IsBlocked') IS NULL
    ALTER TABLE dbo.WmsAfterReturnClaimActions
        ADD IsBlocked BIT NOT NULL CONSTRAINT DF_WmsAfterReturnClaimActions_IsBlocked DEFAULT 0;
GO

SET NOEXEC OFF;
GO
