/*
    E-Ticaret AI Asistanı — Görünüm ayarları: sohbetteki araçlar, logo, başlığın altındaki yazı ve karşılama balonunun süresi.

      dbo.StorefrontWidgets.IsPhotoEnabled         ziyaretçi fotoğraf gönderip ürün arayabilir
      dbo.StorefrontWidgets.IsVoiceEnabled         ziyaretçi sesli mesaj gönderebilir
      dbo.StorefrontWidgets.IsRatingEnabled        sohbetin sonunda puan istenir
      dbo.StorefrontWidgets.IsFeedbackEnabled      cevabın altında Yeterli / Yetersiz düğmeleri durur
      dbo.StorefrontWidgets.LogoUrl                asistanın simgesi yerine görünen logo; boşsa hazır simge
      dbo.StorefrontWidgets.Subtitle               sohbet başlığının altındaki yazı; boşsa hazır metin
      dbo.StorefrontWidgets.LauncherDelaySeconds   karşılama balonu kaç saniye sonra çıkar

    Araçlar var olan kayıtlarda açık gelir; sohbet bugünkü gibi çalışır. İdempotenttir. API açılırken de çalışır (gömülü:
    StorefrontChatTools.Fields.sql, AppSchemaInstaller); API'nin bu sürümü kolonlar olmadan asistan ayarlarını okuyamaz. GO ve
    süslü ayraç kullanılmaz (EF, script'i biçim metni olarak okur).
    Önkoşul: CreateStorefrontTables.sql.
*/
IF COL_LENGTH(N'dbo.StorefrontWidgets', N'IsPhotoEnabled') IS NULL
    ALTER TABLE dbo.StorefrontWidgets
        ADD IsPhotoEnabled BIT NOT NULL CONSTRAINT DF_StorefrontWidgets_IsPhotoEnabled DEFAULT 1;

IF COL_LENGTH(N'dbo.StorefrontWidgets', N'IsVoiceEnabled') IS NULL
    ALTER TABLE dbo.StorefrontWidgets
        ADD IsVoiceEnabled BIT NOT NULL CONSTRAINT DF_StorefrontWidgets_IsVoiceEnabled DEFAULT 1;

IF COL_LENGTH(N'dbo.StorefrontWidgets', N'IsRatingEnabled') IS NULL
    ALTER TABLE dbo.StorefrontWidgets
        ADD IsRatingEnabled BIT NOT NULL CONSTRAINT DF_StorefrontWidgets_IsRatingEnabled DEFAULT 1;

IF COL_LENGTH(N'dbo.StorefrontWidgets', N'IsFeedbackEnabled') IS NULL
    ALTER TABLE dbo.StorefrontWidgets
        ADD IsFeedbackEnabled BIT NOT NULL CONSTRAINT DF_StorefrontWidgets_IsFeedbackEnabled DEFAULT 1;

IF COL_LENGTH(N'dbo.StorefrontWidgets', N'LogoUrl') IS NULL
    ALTER TABLE dbo.StorefrontWidgets ADD LogoUrl NVARCHAR(500) NULL;

IF COL_LENGTH(N'dbo.StorefrontWidgets', N'Subtitle') IS NULL
    ALTER TABLE dbo.StorefrontWidgets ADD Subtitle NVARCHAR(40) NULL;

IF COL_LENGTH(N'dbo.StorefrontWidgets', N'LauncherDelaySeconds') IS NULL
    ALTER TABLE dbo.StorefrontWidgets
        ADD LauncherDelaySeconds INT NOT NULL CONSTRAINT DF_StorefrontWidgets_LauncherDelaySeconds DEFAULT 3;
