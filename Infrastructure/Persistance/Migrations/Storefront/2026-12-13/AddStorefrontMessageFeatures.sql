/*
    E-Ticaret AI Asistanı — Sohbetler ekranı: tepki, mesaj düzenleme, yıldız, iletme ve mesaj bilgisi.

      dbo.StorefrontChatMessages  + OperatorReaction / VisitorReaction: temsilcinin ve ziyaretçinin mesaja bıraktığı emoji
                                  + EditedDate: temsilcinin mesajı düzenlediği an
                                  + IsStarred: panelde yıldızlandı
                                  + IsForwarded: başka bir sohbetten iletildi
                                  + DeliveredDate / ReadDate: cevabın ziyaretçiye ulaştığı ve görüldüğü an; eski mesajlarda
                                    boş kalır (saati bilinmiyor)
                                  + IX_StorefrontChatMessages_Starred: "Yıldızlı" görünümü

    Önkoşul: AddStorefrontConversationTools.sql. API'den önce çalıştırılır.
    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF COL_LENGTH(N'dbo.StorefrontChatMessages', N'OperatorReaction') IS NULL
    ALTER TABLE dbo.StorefrontChatMessages ADD OperatorReaction NVARCHAR(16) NULL;
IF COL_LENGTH(N'dbo.StorefrontChatMessages', N'VisitorReaction') IS NULL
    ALTER TABLE dbo.StorefrontChatMessages ADD VisitorReaction NVARCHAR(16) NULL;
IF COL_LENGTH(N'dbo.StorefrontChatMessages', N'EditedDate') IS NULL
    ALTER TABLE dbo.StorefrontChatMessages ADD EditedDate DATETIME2 NULL;
IF COL_LENGTH(N'dbo.StorefrontChatMessages', N'IsStarred') IS NULL
    ALTER TABLE dbo.StorefrontChatMessages ADD IsStarred BIT NOT NULL
        CONSTRAINT DF_StorefrontChatMessages_IsStarred DEFAULT 0;
IF COL_LENGTH(N'dbo.StorefrontChatMessages', N'IsForwarded') IS NULL
    ALTER TABLE dbo.StorefrontChatMessages ADD IsForwarded BIT NOT NULL
        CONSTRAINT DF_StorefrontChatMessages_IsForwarded DEFAULT 0;
IF COL_LENGTH(N'dbo.StorefrontChatMessages', N'DeliveredDate') IS NULL
    ALTER TABLE dbo.StorefrontChatMessages ADD DeliveredDate DATETIME2 NULL;
IF COL_LENGTH(N'dbo.StorefrontChatMessages', N'ReadDate') IS NULL
    ALTER TABLE dbo.StorefrontChatMessages ADD ReadDate DATETIME2 NULL;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_StorefrontChatMessages_Starred' AND object_id = OBJECT_ID(N'dbo.StorefrontChatMessages'))
    CREATE INDEX IX_StorefrontChatMessages_Starred ON dbo.StorefrontChatMessages (SessionId) WHERE IsStarred = 1;
GO
