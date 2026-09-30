/*
    Iade talebi yalnizca Kabul (4) veya Red (5) ile sonuclanir: ara tasima durumlari
    1 Yolda, 2 Depoya Ulasti, 3 Kontrol Edildi pasife alinir (IsActive = 0).

    Satirlar silinmez: dbo.WmsClaimStatusMappings'teki pazaryeri eslemeleri (Trendyol
    WaitingInAction / InAnalysis) ve bu durumda kalmis gecmis belgeler bu kodlara FK verir;
    silinse aktarim ve belge okumasi bozulur. Pasif kod panelde secilemez, belge
    aciklamasi okunmaya devam eder.

    Aktif kalanlar: 0 Olustu (yeni talep), 4 Kabul, 5 Red, 9 Iptal.

    Kurulu veritabani icin calistirilir (yeni kurulumda CreateWmsDatabase.sql zaten pasif seed eder).
    Script tekrar calistirilabilir.
*/
USE BgzHub;
GO

SET NOCOUNT ON;

IF OBJECT_ID(N'dbo.WmsReturnClaimStatus', N'U') IS NULL
BEGIN
    RAISERROR(N'dbo.WmsReturnClaimStatus yok; once Wms/2026-09-29/RenameWmsClaimStatus.sql calistirilmali.', 16, 1);
    SET NOEXEC ON;
END
GO

UPDATE dbo.WmsReturnClaimStatus
SET IsActive = 0,
    UpdatedDate = GETUTCDATE()
WHERE StatusCode IN (1, 2, 3)
  AND IsActive = 1;
GO

SET NOEXEC OFF;
GO
