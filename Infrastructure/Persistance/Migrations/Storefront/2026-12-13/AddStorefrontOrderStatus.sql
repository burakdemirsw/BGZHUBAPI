/*
    E-Ticaret AI Asistanı — sohbette sipariş durumu (telefon SMS koduyla doğrulanır).

      dbo.StorefrontWidgets       IsOrderStatusEnabled (varsayılan kapalı), OrderStatusSmsCompanyExtensionId (SMS terminali)

    Önkoşul: CreateStorefrontTables.sql. API'den önce çalıştırılır; eski API'yi etkilemez. Var olan kayıtlar değişmez.
    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF COL_LENGTH(N'dbo.StorefrontWidgets', N'IsOrderStatusEnabled') IS NULL
    ALTER TABLE dbo.StorefrontWidgets
        ADD IsOrderStatusEnabled BIT NOT NULL CONSTRAINT DF_StorefrontWidgets_IsOrderStatusEnabled DEFAULT 0;
GO

IF COL_LENGTH(N'dbo.StorefrontWidgets', N'OrderStatusSmsCompanyExtensionId') IS NULL
    ALTER TABLE dbo.StorefrontWidgets
        ADD OrderStatusSmsCompanyExtensionId UNIQUEIDENTIFIER NULL;
GO
