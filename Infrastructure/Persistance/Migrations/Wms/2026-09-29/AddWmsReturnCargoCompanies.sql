/*
    WmsReturnCargoCompanies: iade ekranında müşteriye sunulan kargo şirketleri.

    Kod ve ad WmsDeliveryCompany / WmsDeliveryCompanyDesc'ten gelir, burada tekrar edilmez; bu tablo
    yalnızca iade gönderimine özel bilgileri taşır: anlaşmalı müşteri no, hesap ünvanı, logo, sıra.

    Önkoşul: dbo.WmsDeliveryCompany dolu olmalı (şirketin kargo firmaları tanımlı).
    Kurulu veritabanı için çalıştırılır (yeni kurulumda CreateWmsDatabase.sql zaten içerir).
    Script tekrar çalıştırılabilir.
*/
USE NebimAI;
GO

SET NOCOUNT ON;

IF OBJECT_ID(N'dbo.WmsReturnCargoCompanies', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WmsReturnCargoCompanies
    (
        Id                          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_WmsReturnCargoCompanies PRIMARY KEY DEFAULT NEWID(),
        CompanyId                   UNIQUEIDENTIFIER NOT NULL,
        DeliveryCompanyCode         NVARCHAR(10)     NOT NULL,
        CargoExtensionId            UNIQUEIDENTIFIER NULL,
        LogoUrl                     NVARCHAR(1000)   NULL,
        CustomerNo                  NVARCHAR(50)     NULL,
        AccountTitle                NVARCHAR(200)    NULL,
        SortOrder                   INT              NOT NULL DEFAULT 0,
        IsActive                    BIT              NOT NULL DEFAULT 1,
        CreatedUserId               UNIQUEIDENTIFIER NOT NULL,
        CreatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        LastUpdatedUserId           UNIQUEIDENTIFIER NOT NULL,
        UpdatedDate                 DATETIME         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT UQ_WmsReturnCargoCompanies UNIQUE (CompanyId, DeliveryCompanyCode),
        CONSTRAINT FK_WmsReturnCargoCompanies_DeliveryCompany FOREIGN KEY (CompanyId, DeliveryCompanyCode) REFERENCES dbo.WmsDeliveryCompany (CompanyId, DeliveryCompanyCode),
        CONSTRAINT FK_WmsReturnCargoCompanies_Extension FOREIGN KEY (CargoExtensionId) REFERENCES dbo.ExtensionDefinitions (Id),
        CONSTRAINT FK_WmsReturnCargoCompanies_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
        CONSTRAINT FK_WmsReturnCargoCompanies_CreatedUser FOREIGN KEY (CreatedUserId) REFERENCES dbo.Users (Id),
        CONSTRAINT FK_WmsReturnCargoCompanies_LastUpdatedUser FOREIGN KEY (LastUpdatedUserId) REFERENCES dbo.Users (Id)
    );
END
GO
