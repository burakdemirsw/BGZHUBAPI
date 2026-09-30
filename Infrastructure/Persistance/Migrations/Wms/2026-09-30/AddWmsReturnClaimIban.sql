/*
    WmsReturnClaims: musterinin iade talebinde bildirdigi hesap ve ad bilgileri.

      Iban                    -> para iadesi icin verdigi IBAN
      IbanAccountDescription  -> hesap sahibinin adi/unvani
      CustomerDescription     -> musterinin talepte yazdigi ad/unvan

    Belgeyi musteri actigi icin bu alanlar kullanici kartindan degil talep ekranindan gelir.

    Kurulu veritabani icin calistirilir (yeni kurulumda CreateWmsDatabase.sql zaten icerir).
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

IF COL_LENGTH(N'dbo.WmsReturnClaims', N'Iban') IS NULL
    ALTER TABLE dbo.WmsReturnClaims ADD Iban NVARCHAR(34) NULL;
GO

IF COL_LENGTH(N'dbo.WmsReturnClaims', N'IbanAccountDescription') IS NULL
    ALTER TABLE dbo.WmsReturnClaims ADD IbanAccountDescription NVARCHAR(200) NULL;
GO

IF COL_LENGTH(N'dbo.WmsReturnClaims', N'CustomerDescription') IS NULL
    ALTER TABLE dbo.WmsReturnClaims ADD CustomerDescription NVARCHAR(200) NULL;
GO

SET NOEXEC OFF;
GO
