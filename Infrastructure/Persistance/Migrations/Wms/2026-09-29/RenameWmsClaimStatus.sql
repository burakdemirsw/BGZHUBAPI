/*
    dbo.WmsClaimStatus → dbo.WmsReturnClaimStatus (+ MatchKeywords kaldırılır).

    Tablo yalnızca iade belgelerinin durumunu tutuyor; adı buna göre değiştirilir. Sağlayıcının ham
    durumunu otomatik eşlemek için kullanılan MatchKeywords kolonu kullanılmıyor, düşürülür
    (ham durum eşlemesi dbo.WmsClaimStatusMappings tablosundadır).

    Kısıt adları da yeni ada çevrilir; tabloya FK veren belge tabloları (WmsClaims, WmsClaimLines,
    WmsReturnClaims, WmsReturnClaimLines, WmsClaimStatusMappings) sp_rename sonrası yeni adı gösterir.

    Önkoşul: MergeWmsClaimStatusDesc.sql çalıştırılmış olmalı (StatusDescription kolonu).
    Script tekrar çalıştırılabilir.
*/
USE NebimAI;
GO

SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON;
GO

IF OBJECT_ID(N'dbo.WmsClaimStatus', N'U') IS NOT NULL
   AND OBJECT_ID(N'dbo.WmsReturnClaimStatus', N'U') IS NULL
BEGIN
    EXEC sp_rename N'dbo.WmsClaimStatus', N'WmsReturnClaimStatus';

    IF OBJECT_ID(N'dbo.PK_WmsClaimStatus') IS NOT NULL
        EXEC sp_rename N'dbo.PK_WmsClaimStatus', N'PK_WmsReturnClaimStatus', N'OBJECT';
    IF OBJECT_ID(N'dbo.UQ_WmsClaimStatus_StatusCode') IS NOT NULL
        EXEC sp_rename N'dbo.UQ_WmsClaimStatus_StatusCode', N'UQ_WmsReturnClaimStatus_StatusCode', N'OBJECT';
    IF OBJECT_ID(N'dbo.FK_WmsClaimStatus_CreatedUser') IS NOT NULL
        EXEC sp_rename N'dbo.FK_WmsClaimStatus_CreatedUser', N'FK_WmsReturnClaimStatus_CreatedUser', N'OBJECT';
    IF OBJECT_ID(N'dbo.FK_WmsClaimStatus_LastUpdatedUser') IS NOT NULL
        EXEC sp_rename N'dbo.FK_WmsClaimStatus_LastUpdatedUser', N'FK_WmsReturnClaimStatus_LastUpdatedUser', N'OBJECT';
END
GO

IF COL_LENGTH(N'dbo.WmsReturnClaimStatus', N'MatchKeywords') IS NOT NULL
    ALTER TABLE dbo.WmsReturnClaimStatus DROP COLUMN MatchKeywords;
GO
