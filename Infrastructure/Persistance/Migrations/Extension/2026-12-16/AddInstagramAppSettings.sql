/*
    Instagram webhook ayarı veritabanında: Meta uygulamasının doğrulama anahtarı ve bildirim imzasını doğrulayan gizli
    anahtarlar sunucunun ayar dosyasına girmeden yazılabilsin.

      dbo.InstagramAppSettings  tek satır, bütün firmalarda ortak. WebhookVerifyToken: Meta panelinde webhook kurulurken
                                yazılan doğrulama anahtarı. AppSecrets: satır başına bir gizli anahtar (Meta "App secret",
                                "Instagram app secret"); imza bunlardan biriyle tutarsa bildirim kabul edilir.

    appsettings → "Instagram" doluysa o önce gelir (gizli anahtarlar ikisinden birleşir); API tabloyu bir dakika önbellekte
    tutar. Değerler bu scriptte yoktur, ayrıca yazılır (repoya gizli anahtar yazılmaz).

    Kolon boyları Persistance/Context/AIMessageDbContext.cs ile aynıdır. API'den önce çalıştırılır.
    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF OBJECT_ID(N'dbo.InstagramAppSettings', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.InstagramAppSettings
    (
        Id                 UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_InstagramAppSettings PRIMARY KEY DEFAULT NEWID(),
        WebhookVerifyToken NVARCHAR(200)    NULL,
        AppSecrets         NVARCHAR(1000)   NULL,
        CreatedDate        DATETIME2        NOT NULL CONSTRAINT DF_InstagramAppSettings_CreatedDate DEFAULT SYSUTCDATETIME(),
        UpdatedDate        DATETIME2        NOT NULL CONSTRAINT DF_InstagramAppSettings_UpdatedDate DEFAULT SYSUTCDATETIME()
    );
END
GO
