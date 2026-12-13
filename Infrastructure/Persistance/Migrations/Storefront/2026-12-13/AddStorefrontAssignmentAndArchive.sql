/*
    E-Ticaret AI Asistanı — Sohbetler ekranında atama ve arşiv.

      dbo.StorefrontChatSessions   + AssignedUserId / AssignedByUserId / AssignedDate: sohbetle ilgilenecek kullanıcı, atayan
                                     ve zamanı (UTC); atanmadıysa boş
                                   + IsArchived / ArchivedByUserId / ArchivedDate: arşive kaldırıldı; ziyaretçi yeniden
                                     yazınca API arşivden çıkarır

    Önkoşul: AddStorefrontConversations.sql. API'den önce çalıştırılır.
    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF COL_LENGTH(N'dbo.StorefrontChatSessions', N'AssignedUserId') IS NULL
    ALTER TABLE dbo.StorefrontChatSessions ADD AssignedUserId UNIQUEIDENTIFIER NULL;
IF COL_LENGTH(N'dbo.StorefrontChatSessions', N'AssignedByUserId') IS NULL
    ALTER TABLE dbo.StorefrontChatSessions ADD AssignedByUserId UNIQUEIDENTIFIER NULL;
IF COL_LENGTH(N'dbo.StorefrontChatSessions', N'AssignedDate') IS NULL
    ALTER TABLE dbo.StorefrontChatSessions ADD AssignedDate DATETIME2 NULL;

IF COL_LENGTH(N'dbo.StorefrontChatSessions', N'IsArchived') IS NULL
    ALTER TABLE dbo.StorefrontChatSessions ADD IsArchived BIT NOT NULL
        CONSTRAINT DF_StorefrontChatSessions_IsArchived DEFAULT 0;
IF COL_LENGTH(N'dbo.StorefrontChatSessions', N'ArchivedByUserId') IS NULL
    ALTER TABLE dbo.StorefrontChatSessions ADD ArchivedByUserId UNIQUEIDENTIFIER NULL;
IF COL_LENGTH(N'dbo.StorefrontChatSessions', N'ArchivedDate') IS NULL
    ALTER TABLE dbo.StorefrontChatSessions ADD ArchivedDate DATETIME2 NULL;
GO
