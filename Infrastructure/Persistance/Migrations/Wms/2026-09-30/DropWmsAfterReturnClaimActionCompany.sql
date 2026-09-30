/*
    WmsAfterReturnClaimActions artik sirket bazinda degildir: iade sonrasi islem secenekleri
    (para iadesi / hediye ceki / degisim) tum sirketler icin ortaktir.

      - CompanyId kolonu, Companies FK'si ve UQ(CompanyId, ActionCode) kaldirilir.
      - Ayni ActionCode'un sirket basina tekrar eden satirlari tek satira indirilir (en eski kayit kalir).
      - WmsReturnClaims.AfterReturnActionCode FK'si (CompanyId, ActionCode) yerine yalnizca ActionCode'a baglanir.

    Onkosul: Wms/2026-09-29/RenameWmsReturnClaimTables.sql (tablo adi WmsAfterReturnClaimActions olmali).
    Script tekrar calistirilabilir.
*/
USE BgzHub;
GO

SET NOCOUNT ON;

IF OBJECT_ID(N'dbo.WmsAfterReturnClaimActions', N'U') IS NULL
BEGIN
    RAISERROR(N'dbo.WmsAfterReturnClaimActions yok; once Wms/2026-09-29 script''leri calistirilmali.', 16, 1);
    SET NOEXEC ON;
END
GO

-- Sirket bazli FK once dusurulur; kolon kaldirildiktan sonra ActionCode uzerinden yeniden kurulur.
IF OBJECT_ID(N'dbo.FK_WmsReturnClaims_AfterReturnActions', N'F') IS NOT NULL
    ALTER TABLE dbo.WmsReturnClaims DROP CONSTRAINT FK_WmsReturnClaims_AfterReturnActions;
GO

IF COL_LENGTH(N'dbo.WmsAfterReturnClaimActions', N'CompanyId') IS NOT NULL
BEGIN
    -- Ayni kod birden fazla sirkette tanimliysa en eski satir korunur.
    WITH duplicates AS (
        SELECT Id,
               ROW_NUMBER() OVER (PARTITION BY ActionCode ORDER BY CreatedDate, Id) AS RowNo
        FROM dbo.WmsAfterReturnClaimActions
    )
    DELETE FROM duplicates WHERE RowNo > 1;

    IF OBJECT_ID(N'dbo.UQ_WmsAfterReturnClaimActions_ActionCode', N'UQ') IS NOT NULL
        ALTER TABLE dbo.WmsAfterReturnClaimActions DROP CONSTRAINT UQ_WmsAfterReturnClaimActions_ActionCode;

    IF OBJECT_ID(N'dbo.FK_WmsAfterReturnClaimActions_Companies', N'F') IS NOT NULL
        ALTER TABLE dbo.WmsAfterReturnClaimActions DROP CONSTRAINT FK_WmsAfterReturnClaimActions_Companies;

    ALTER TABLE dbo.WmsAfterReturnClaimActions DROP COLUMN CompanyId;
END
GO

IF OBJECT_ID(N'dbo.UQ_WmsAfterReturnClaimActions_ActionCode', N'UQ') IS NULL
    ALTER TABLE dbo.WmsAfterReturnClaimActions
        ADD CONSTRAINT UQ_WmsAfterReturnClaimActions_ActionCode UNIQUE (ActionCode);
GO

IF OBJECT_ID(N'dbo.FK_WmsReturnClaims_AfterReturnActions', N'F') IS NULL
    ALTER TABLE dbo.WmsReturnClaims
        ADD CONSTRAINT FK_WmsReturnClaims_AfterReturnActions
        FOREIGN KEY (AfterReturnActionCode) REFERENCES dbo.WmsAfterReturnClaimActions (ActionCode);
GO

-- Varsayilan secenekler eksikse eklenir (sirket bazli seed'lerin hepsi silinmis olabilir).
DECLARE @SystemUserId UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.Users ORDER BY CreatedDate, Id);

IF @SystemUserId IS NOT NULL
BEGIN
    MERGE dbo.WmsAfterReturnClaimActions AS target
    USING (VALUES
        (N'REFUND',   N'Kredi kartıma para iadesi yapılmasını istiyorum.',  10),
        (N'GIFTCARD', N'Hediye çeki / mağaza puanı olarak iade edilsin.',   20),
        (N'EXCHANGE', N'Ürünü farklı bir beden ile değiştirmek istiyorum.', 30)
    ) AS source (ActionCode, ActionDescription, SortOrder)
    ON target.ActionCode = source.ActionCode
    WHEN NOT MATCHED THEN
        INSERT (Id, CreatedUserId, LastUpdatedUserId, ActionCode, ActionDescription, SortOrder)
        VALUES (NEWID(), @SystemUserId, @SystemUserId, source.ActionCode,
                source.ActionDescription, source.SortOrder);
END
GO

SET NOEXEC OFF;
GO
