/*
    E-Ticaret AI Asistanı — ziyaretçinin sohbete verdiği puan.

      dbo.StorefrontChatSessions   + RatingScore: 1-5, puan verilmediyse boş
                                   + RatingComment: puanla birlikte yazılan isteğe bağlı yorum
                                   + RatedDate: puanın son verildiği zaman (UTC)

    Önkoşul: CreateStorefrontTables.sql. API'den önce çalıştırılır.
    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF COL_LENGTH(N'dbo.StorefrontChatSessions', N'RatingScore') IS NULL
    ALTER TABLE dbo.StorefrontChatSessions ADD RatingScore TINYINT NULL
        CONSTRAINT CK_StorefrontChatSessions_RatingScore CHECK (RatingScore BETWEEN 1 AND 5);
GO

IF COL_LENGTH(N'dbo.StorefrontChatSessions', N'RatingComment') IS NULL
    ALTER TABLE dbo.StorefrontChatSessions ADD RatingComment NVARCHAR(500) NULL;
GO

IF COL_LENGTH(N'dbo.StorefrontChatSessions', N'RatedDate') IS NULL
    ALTER TABLE dbo.StorefrontChatSessions ADD RatedDate DATETIME2 NULL;
GO
