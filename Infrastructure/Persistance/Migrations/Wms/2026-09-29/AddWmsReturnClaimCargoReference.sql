/*
    dbo.WmsReturnClaims.CargoReferenceId: iade talebinin açık kargo gönderisinin firmaya giden
    referans numarası (dbo.WmsReturnClaimCargos.ReferenceNumber).

    Talep zaten hangi firmaya verildiğini (CargoExtensionId) ve takip numarasını tutuyordu;
    gönderiyi firmada bulmak/iptal etmek için kullanılan referans numarası da belgede okunabilsin
    diye eklenir. Gönderi iptal edilince CargoTrackingNumber ile birlikte düşer.

    Önkoşul: AddWmsReturnClaims.sql ve AddWmsReturnClaimCargos.sql çalıştırılmış olmalı.
    Script tekrar çalıştırılabilir.
*/
USE NebimAI;
GO

SET NOCOUNT ON;
GO

IF OBJECT_ID(N'dbo.WmsReturnClaims', N'U') IS NULL
BEGIN
    RAISERROR(N'dbo.WmsReturnClaims yok; once AddWmsReturnClaims.sql calistirilmali.', 16, 1);
    SET NOEXEC ON;
END
GO

IF COL_LENGTH(N'dbo.WmsReturnClaims', N'CargoReferenceId') IS NULL
    ALTER TABLE dbo.WmsReturnClaims ADD CargoReferenceId NVARCHAR(50) NULL;
GO

-- Mevcut taleplerin açık gönderisindeki referans numarası belgeye taşınır.
IF OBJECT_ID(N'dbo.WmsReturnClaimCargos', N'U') IS NOT NULL
    UPDATE c
       SET c.CargoReferenceId = g.ReferenceNumber
      FROM dbo.WmsReturnClaims AS c
     CROSS APPLY (
            SELECT TOP 1 k.ReferenceNumber
              FROM dbo.WmsReturnClaimCargos AS k
             WHERE k.ReturnClaimId = c.Id
               AND k.IsCancelled = 0
             ORDER BY k.CreatedDate DESC
     ) AS g
     WHERE c.CargoReferenceId IS NULL;
GO

SET NOEXEC OFF;
GO
