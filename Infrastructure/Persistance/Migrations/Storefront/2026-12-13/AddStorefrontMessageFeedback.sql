/*
    E-Ticaret AI Asistanı — ziyaretçinin asistanın cevabını değerlendirmesi (Yeterli / Yetersiz).

      dbo.StorefrontChatMessages   + IsLiked: 1 yeterli, 0 yetersiz, değerlendirilmediyse boş
                                   + IX_StorefrontChatMessages_Disliked: yetersiz bulunan cevaplar (Sohbetler'deki görünüm)

    Önkoşul: CreateStorefrontTables.sql. API'den önce çalıştırılır.
    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF COL_LENGTH(N'dbo.StorefrontChatMessages', N'IsLiked') IS NULL
    ALTER TABLE dbo.StorefrontChatMessages ADD IsLiked BIT NULL;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes
               WHERE name = N'IX_StorefrontChatMessages_Disliked' AND object_id = OBJECT_ID(N'dbo.StorefrontChatMessages'))
    CREATE INDEX IX_StorefrontChatMessages_Disliked ON dbo.StorefrontChatMessages (SessionId) WHERE IsLiked = 0;
GO
