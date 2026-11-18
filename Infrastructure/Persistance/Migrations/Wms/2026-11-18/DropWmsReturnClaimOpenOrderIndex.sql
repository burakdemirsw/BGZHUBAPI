/*
    Iade talebi siparis bazindan urun satiri + adet bazina gecti: ayni siparise birden cok talep
    acilabilir (her talep kendi belge numarasini ve kargo gonderisini alir), ancak bir adet yalnizca
    bir kez iade edilir. Iptal edilmemis her talep (acik, kabul, red) satirin adedini tuketir.

    "Siparise iptal edilmemis tek talep" kuralinin DB karsiligi olan UQ_WmsReturnClaims_OpenOrder
    kaldirilir. Eszamanli iki talebin ayni adedi almasini artik servis engeller: talep transaction'i
    icinde siparis bazinda sp_getapplock alinir ve kalan adet kilit altinda yeniden okunur
    (WmsReturnClaimService.AcquireOrderLockAsync).

    Siparis bazli okuma IX_WmsReturnClaims_Order (CompanyId, OrderNumber) indeksiyle devam eder.

    Kurulu veritabani icin calistirilir (yeni kurulumda CreateWmsDatabase.sql indeksi zaten acmaz).
    Script tekrar calistirilabilir.
*/
USE BgzHub;
GO

SET NOCOUNT ON;

IF OBJECT_ID(N'dbo.WmsReturnClaims', N'U') IS NULL
BEGIN
    RAISERROR(N'dbo.WmsReturnClaims yok; once Wms/2026-09-29/AddWmsReturnClaims.sql calistirilmali.', 16, 1);
    SET NOEXEC ON;
END
GO

IF EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.WmsReturnClaims') AND name = N'UQ_WmsReturnClaims_OpenOrder')
    DROP INDEX UQ_WmsReturnClaims_OpenOrder ON dbo.WmsReturnClaims;
GO

SET NOEXEC OFF;
GO
