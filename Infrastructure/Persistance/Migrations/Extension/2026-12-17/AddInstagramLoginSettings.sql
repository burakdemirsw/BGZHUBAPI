/*
    "Instagram ile bağlan" (Facebook Login for Business) için Meta uygulamasının bilgileri dbo.InstagramAppSettings'e eklenir:

      AppId          Meta uygulamasının kimliği (App ID).
      AppSecret      Meta uygulamasının gizli anahtarı (App secret); pencereden dönen kod anahtara çevrilirken gönderilir.
      LoginConfigId  Meta panelinde Facebook Login for Business → Configurations'ta oluşturulan yapılandırmanın kimliği
                     (anahtar türü: sistem kullanıcısı; izinler: instagram_basic, instagram_manage_messages, business_management).

    appsettings → "Instagram" doluysa o önce gelir. Değerler bu scriptte yoktur, ayrıca yazılır (repoya gizli anahtar yazılmaz).
    Pencerenin dönüş adresi (Eklenti Ayarları, ör. https://hub.raftakip.com/admin/company-extension-settings) Meta panelinde
    "Valid OAuth Redirect URIs" listesine eklenir.

    Kolon boyları Persistance/Context/AIMessageDbContext.cs ile aynıdır. API'den önce çalıştırılır.
    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF COL_LENGTH(N'dbo.InstagramAppSettings', N'AppId') IS NULL
    ALTER TABLE dbo.InstagramAppSettings ADD AppId NVARCHAR(50) NULL;
GO

IF COL_LENGTH(N'dbo.InstagramAppSettings', N'AppSecret') IS NULL
    ALTER TABLE dbo.InstagramAppSettings ADD AppSecret NVARCHAR(200) NULL;
GO

IF COL_LENGTH(N'dbo.InstagramAppSettings', N'LoginConfigId') IS NULL
    ALTER TABLE dbo.InstagramAppSettings ADD LoginConfigId NVARCHAR(50) NULL;
GO
