/*
    WmsReturnClaimCargoCompanies: iade ekranında müşteriye sunulan kargo şirketleri.

    Kargo firması extension tanımıyla (dbo.ExtensionDefinitions) seçilir; ad oradan gelir, burada
    tekrar edilmez. Tablo yalnızca iade gönderimine özel bilgileri taşır: anlaşmalı müşteri no,
    hesap ünvanı, sıra.

    Önkoşul: dbo.ExtensionDefinitions dolu olmalı (kargo firmalarının extension tanımları).
    Kurulu veritabanı için çalıştırılır (yeni kurulumda CreateWmsDatabase.sql zaten içerir).
    Script tekrar çalıştırılabilir.
*/
USE NebimAI;
GO

SET NOCOUNT ON;

-- Tablo daha önce WmsClaimCargoCompanies adıyla kurulduysa adı ve kısıtları çevrilir.
IF OBJECT_ID(N'dbo.WmsClaimCargoCompanies', N'U') IS NOT NULL
   AND OBJECT_ID(N'dbo.WmsReturnClaimCargoCompanies', N'U') IS NULL
BEGIN
    EXEC sp_rename N'dbo.WmsClaimCargoCompanies', N'WmsReturnClaimCargoCompanies';
    IF OBJECT_ID(N'dbo.PK_WmsClaimCargoCompanies') IS NOT NULL
        EXEC sp_rename N'dbo.PK_WmsClaimCargoCompanies', N'PK_WmsReturnClaimCargoCompanies', N'OBJECT';
    IF OBJECT_ID(N'dbo.UQ_WmsClaimCargoCompanies') IS NOT NULL
        EXEC sp_rename N'dbo.UQ_WmsClaimCargoCompanies', N'UQ_WmsReturnClaimCargoCompanies', N'OBJECT';
    IF OBJECT_ID(N'dbo.FK_WmsClaimCargoCompanies_Extension') IS NOT NULL
        EXEC sp_rename N'dbo.FK_WmsClaimCargoCompanies_Extension', N'FK_WmsReturnClaimCargoCompanies_Extension', N'OBJECT';
    IF OBJECT_ID(N'dbo.FK_WmsClaimCargoCompanies_Companies') IS NOT NULL
        EXEC sp_rename N'dbo.FK_WmsClaimCargoCompanies_Companies', N'FK_WmsReturnClaimCargoCompanies_Companies', N'OBJECT';
    IF OBJECT_ID(N'dbo.FK_WmsClaimCargoCompanies_CreatedUser') IS NOT NULL
        EXEC sp_rename N'dbo.FK_WmsClaimCargoCompanies_CreatedUser', N'FK_WmsReturnClaimCargoCompanies_CreatedUser', N'OBJECT';
    IF OBJECT_ID(N'dbo.FK_WmsClaimCargoCompanies_LastUpdatedUser') IS NOT NULL
        EXEC sp_rename N'dbo.FK_WmsClaimCargoCompanies_LastUpdatedUser', N'FK_WmsReturnClaimCargoCompanies_LastUpdatedUser', N'OBJECT';
END
GO

-- Tablo daha önce WmsReturnCargoCompanies adıyla kurulduysa adı ve kısıtları çevrilir; LogoUrl düşürülür.
IF OBJECT_ID(N'dbo.WmsReturnCargoCompanies', N'U') IS NOT NULL
   AND OBJECT_ID(N'dbo.WmsReturnClaimCargoCompanies', N'U') IS NULL
BEGIN
    EXEC sp_rename N'dbo.WmsReturnCargoCompanies', N'WmsReturnClaimCargoCompanies';
    IF OBJECT_ID(N'dbo.PK_WmsReturnCargoCompanies') IS NOT NULL
        EXEC sp_rename N'dbo.PK_WmsReturnCargoCompanies', N'PK_WmsReturnClaimCargoCompanies', N'OBJECT';
    IF OBJECT_ID(N'dbo.UQ_WmsReturnCargoCompanies') IS NOT NULL
        EXEC sp_rename N'dbo.UQ_WmsReturnCargoCompanies', N'UQ_WmsReturnClaimCargoCompanies', N'OBJECT';
    IF OBJECT_ID(N'dbo.FK_WmsReturnCargoCompanies_DeliveryCompany') IS NOT NULL
        EXEC sp_rename N'dbo.FK_WmsReturnCargoCompanies_DeliveryCompany', N'FK_WmsReturnClaimCargoCompanies_DeliveryCompany', N'OBJECT';
    IF OBJECT_ID(N'dbo.FK_WmsReturnCargoCompanies_Extension') IS NOT NULL
        EXEC sp_rename N'dbo.FK_WmsReturnCargoCompanies_Extension', N'FK_WmsReturnClaimCargoCompanies_Extension', N'OBJECT';
    IF OBJECT_ID(N'dbo.FK_WmsReturnCargoCompanies_Companies') IS NOT NULL
        EXEC sp_rename N'dbo.FK_WmsReturnCargoCompanies_Companies', N'FK_WmsReturnClaimCargoCompanies_Companies', N'OBJECT';
    IF OBJECT_ID(N'dbo.FK_WmsReturnCargoCompanies_CreatedUser') IS NOT NULL
        EXEC sp_rename N'dbo.FK_WmsReturnCargoCompanies_CreatedUser', N'FK_WmsReturnClaimCargoCompanies_CreatedUser', N'OBJECT';
    IF OBJECT_ID(N'dbo.FK_WmsReturnCargoCompanies_LastUpdatedUser') IS NOT NULL
        EXEC sp_rename N'dbo.FK_WmsReturnCargoCompanies_LastUpdatedUser', N'FK_WmsReturnClaimCargoCompanies_LastUpdatedUser', N'OBJECT';
END
GO

IF COL_LENGTH(N'dbo.WmsReturnClaimCargoCompanies', N'LogoUrl') IS NOT NULL
    ALTER TABLE dbo.WmsReturnClaimCargoCompanies DROP COLUMN LogoUrl;
GO

-- Kargo firması artık kod değil extension tanımıdır: DeliveryCompanyCode düşürülür, CargoExtensionId
-- zorunlu olur ve tekillik (CompanyId, CargoExtensionId) ikilisine taşınır. Extension'ı olmayan
-- satırlar taşınamaz (hangi firma olduğu kodda kalırdı), bu yüzden silinir.
IF COL_LENGTH(N'dbo.WmsReturnClaimCargoCompanies', N'DeliveryCompanyCode') IS NOT NULL
BEGIN
    DELETE FROM dbo.WmsReturnClaimCargoCompanies WHERE CargoExtensionId IS NULL;

    IF OBJECT_ID(N'dbo.FK_WmsReturnClaimCargoCompanies_DeliveryCompany') IS NOT NULL
        ALTER TABLE dbo.WmsReturnClaimCargoCompanies DROP CONSTRAINT FK_WmsReturnClaimCargoCompanies_DeliveryCompany;

    IF OBJECT_ID(N'dbo.UQ_WmsReturnClaimCargoCompanies') IS NOT NULL
        ALTER TABLE dbo.WmsReturnClaimCargoCompanies DROP CONSTRAINT UQ_WmsReturnClaimCargoCompanies;

    ALTER TABLE dbo.WmsReturnClaimCargoCompanies DROP COLUMN DeliveryCompanyCode;

    ALTER TABLE dbo.WmsReturnClaimCargoCompanies ALTER COLUMN CargoExtensionId UNIQUEIDENTIFIER NOT NULL;

    ALTER TABLE dbo.WmsReturnClaimCargoCompanies
        ADD CONSTRAINT UQ_WmsReturnClaimCargoCompanies UNIQUE (CompanyId, CargoExtensionId);
END
GO

IF OBJECT_ID(N'dbo.WmsReturnClaimCargoCompanies', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsReturnClaimCargoCompanies
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsReturnClaimCargoCompanies PRIMARY KEY DEFAULT NEWID(),
        CompanyId                   UNIQUEIDENTIFIER NOT NULL,
        CargoExtensionId            UNIQUEIDENTIFIER NOT NULL,
        CustomerNo                  NVARCHAR(50)     NULL,
        AccountTitle                NVARCHAR(200)    NULL,
        SortOrder                   INT              NOT NULL DEFAULT 0,
        IsActive                    BIT              NOT NULL DEFAULT 1,
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsReturnClaimCargoCompanies UNIQUE (CompanyId, CargoExtensionId),
        CONSTRAINT FK_WmsReturnClaimCargoCompanies_Extension FOREIGN KEY (CargoExtensionId) REFERENCES dbo.ExtensionDefinitions (Id),
        CONSTRAINT FK_WmsReturnClaimCargoCompanies_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsReturnClaimCargoCompanies_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsReturnClaimCargoCompanies_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO
