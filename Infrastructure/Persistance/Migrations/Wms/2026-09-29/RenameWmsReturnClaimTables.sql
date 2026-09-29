/*
    İade akışı tabloları "ReturnClaim" adlandırmasına çevrilir:
      dbo.WmsReturnReasons            → dbo.WmsReturnClaimReasons
      dbo.WmsAfterReturnActions       → dbo.WmsAfterReturnClaimActions
      dbo.WmsBeforeClaimInstructions  → dbo.WmsBeforeReturnClaimInstructions

    Kısıt adları da yeni ada çevrilir. Bu tablolara FK veren belgeler (WmsReturnClaims,
    WmsReturnClaimLines, WmsClaims, WmsClaimLines, WmsInvoiceLines) sp_rename sonrası yeni adı gösterir;
    FK adları değişmez.

    Kurulu veritabanı için çalıştırılır (yeni kurulumda CreateWmsDatabase.sql zaten yeni adlarla açar).
    Script tekrar çalıştırılabilir.
*/
USE NebimAI;
GO

SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON;
GO

IF OBJECT_ID(N'dbo.WmsReturnReasons', N'U') IS NOT NULL
   AND OBJECT_ID(N'dbo.WmsReturnClaimReasons', N'U') IS NULL
BEGIN
    EXEC sp_rename N'dbo.WmsReturnReasons', N'WmsReturnClaimReasons';

    IF OBJECT_ID(N'dbo.PK_WmsReturnReasons') IS NOT NULL
        EXEC sp_rename N'dbo.PK_WmsReturnReasons', N'PK_WmsReturnClaimReasons', N'OBJECT';
    IF OBJECT_ID(N'dbo.UQ_WmsReturnReasons_ReturnCode') IS NOT NULL
        EXEC sp_rename N'dbo.UQ_WmsReturnReasons_ReturnCode', N'UQ_WmsReturnClaimReasons_ReturnCode', N'OBJECT';
    IF OBJECT_ID(N'dbo.FK_WmsReturnReasons_Companies') IS NOT NULL
        EXEC sp_rename N'dbo.FK_WmsReturnReasons_Companies', N'FK_WmsReturnClaimReasons_Companies', N'OBJECT';
    IF OBJECT_ID(N'dbo.FK_WmsReturnReasons_CreatedUser') IS NOT NULL
        EXEC sp_rename N'dbo.FK_WmsReturnReasons_CreatedUser', N'FK_WmsReturnClaimReasons_CreatedUser', N'OBJECT';
    IF OBJECT_ID(N'dbo.FK_WmsReturnReasons_LastUpdatedUser') IS NOT NULL
        EXEC sp_rename N'dbo.FK_WmsReturnReasons_LastUpdatedUser', N'FK_WmsReturnClaimReasons_LastUpdatedUser', N'OBJECT';
END
GO

IF OBJECT_ID(N'dbo.WmsAfterReturnActions', N'U') IS NOT NULL
   AND OBJECT_ID(N'dbo.WmsAfterReturnClaimActions', N'U') IS NULL
BEGIN
    EXEC sp_rename N'dbo.WmsAfterReturnActions', N'WmsAfterReturnClaimActions';

    IF OBJECT_ID(N'dbo.PK_WmsAfterReturnActions') IS NOT NULL
        EXEC sp_rename N'dbo.PK_WmsAfterReturnActions', N'PK_WmsAfterReturnClaimActions', N'OBJECT';
    IF OBJECT_ID(N'dbo.UQ_WmsAfterReturnActions_ActionCode') IS NOT NULL
        EXEC sp_rename N'dbo.UQ_WmsAfterReturnActions_ActionCode', N'UQ_WmsAfterReturnClaimActions_ActionCode', N'OBJECT';
    IF OBJECT_ID(N'dbo.FK_WmsAfterReturnActions_Companies') IS NOT NULL
        EXEC sp_rename N'dbo.FK_WmsAfterReturnActions_Companies', N'FK_WmsAfterReturnClaimActions_Companies', N'OBJECT';
    IF OBJECT_ID(N'dbo.FK_WmsAfterReturnActions_CreatedUser') IS NOT NULL
        EXEC sp_rename N'dbo.FK_WmsAfterReturnActions_CreatedUser', N'FK_WmsAfterReturnClaimActions_CreatedUser', N'OBJECT';
    IF OBJECT_ID(N'dbo.FK_WmsAfterReturnActions_LastUpdatedUser') IS NOT NULL
        EXEC sp_rename N'dbo.FK_WmsAfterReturnActions_LastUpdatedUser', N'FK_WmsAfterReturnClaimActions_LastUpdatedUser', N'OBJECT';
END
GO

IF OBJECT_ID(N'dbo.WmsBeforeClaimInstructions', N'U') IS NOT NULL
   AND OBJECT_ID(N'dbo.WmsBeforeReturnClaimInstructions', N'U') IS NULL
BEGIN
    EXEC sp_rename N'dbo.WmsBeforeClaimInstructions', N'WmsBeforeReturnClaimInstructions';

    IF OBJECT_ID(N'dbo.PK_WmsBeforeClaimInstructions') IS NOT NULL
        EXEC sp_rename N'dbo.PK_WmsBeforeClaimInstructions', N'PK_WmsBeforeReturnClaimInstructions', N'OBJECT';
    IF OBJECT_ID(N'dbo.UQ_WmsBeforeClaimInstructions_SortOrder') IS NOT NULL
        EXEC sp_rename N'dbo.UQ_WmsBeforeClaimInstructions_SortOrder', N'UQ_WmsBeforeReturnClaimInstructions_SortOrder', N'OBJECT';
    IF OBJECT_ID(N'dbo.FK_WmsBeforeClaimInstructions_Companies') IS NOT NULL
        EXEC sp_rename N'dbo.FK_WmsBeforeClaimInstructions_Companies', N'FK_WmsBeforeReturnClaimInstructions_Companies', N'OBJECT';
    IF OBJECT_ID(N'dbo.FK_WmsBeforeClaimInstructions_CreatedUser') IS NOT NULL
        EXEC sp_rename N'dbo.FK_WmsBeforeClaimInstructions_CreatedUser', N'FK_WmsBeforeReturnClaimInstructions_CreatedUser', N'OBJECT';
    IF OBJECT_ID(N'dbo.FK_WmsBeforeClaimInstructions_LastUpdatedUser') IS NOT NULL
        EXEC sp_rename N'dbo.FK_WmsBeforeClaimInstructions_LastUpdatedUser', N'FK_WmsBeforeReturnClaimInstructions_LastUpdatedUser', N'OBJECT';
END
GO
