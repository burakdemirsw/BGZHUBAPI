/*
    E-Ticaret AI Asistanı — müşteri temsilcisi mesai saatleri.

      dbo.StorefrontWidgets        + IsWorkingHoursEnabled: mesai saatleri ziyaretçiye bildirilsin (varsayılan kapalı)
                                   + WorkingHoursJson: açık günler ve saatleri (Türkiye saati), JSON dizi:
                                     [{"day":1,"openTime":"09:00","closeTime":"18:00"}] (day: 1 Pazartesi ... 7 Pazar;
                                     listede olmayan gün kapalıdır)
                                   + OutOfHoursMessage: mesai dışında temsilciye yazan ziyaretçiye giden metin (boşsa
                                     hazır metin kullanılır)
      dbo.StorefrontChatSessions   + OutOfHoursNoticeDate: mesai dışı bilgisinin son gönderildiği zaman (aynı kapalı
                                     sürede bir kez gönderilir)

    Önkoşul: CreateStorefrontTables.sql. API'den önce çalıştırılır.
    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF COL_LENGTH(N'dbo.StorefrontWidgets', N'IsWorkingHoursEnabled') IS NULL
    ALTER TABLE dbo.StorefrontWidgets ADD IsWorkingHoursEnabled BIT NOT NULL
        CONSTRAINT DF_StorefrontWidgets_IsWorkingHoursEnabled DEFAULT (0);
GO

IF COL_LENGTH(N'dbo.StorefrontWidgets', N'WorkingHoursJson') IS NULL
    ALTER TABLE dbo.StorefrontWidgets ADD WorkingHoursJson NVARCHAR(1000) NULL;
GO

IF COL_LENGTH(N'dbo.StorefrontWidgets', N'OutOfHoursMessage') IS NULL
    ALTER TABLE dbo.StorefrontWidgets ADD OutOfHoursMessage NVARCHAR(300) NULL;
GO

IF COL_LENGTH(N'dbo.StorefrontChatSessions', N'OutOfHoursNoticeDate') IS NULL
    ALTER TABLE dbo.StorefrontChatSessions ADD OutOfHoursNoticeDate DATETIME2 NULL;
GO
