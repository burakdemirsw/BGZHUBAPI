/*
    E-Ticaret AI Asistanı — Sohbetler ekranı (panelden canlı izleme ve temsilci cevabı).

      dbo.StorefrontChatSessions   + IsAiPaused / AiPausedByUserId / AiPausedDate: temsilci sohbeti devraldı, AI cevap
                                     vermez (ilk temsilci mesajı açar, panelden "AI'ya devret" kapatır)
                                   + LastMessageDate / LastMessagePreview / LastMessageRoleCode: listedeki son mesaj
                                     (mesajı olmayan oturum listelenmez)
                                   + UnreadCount: panelde okunmamış ziyaretçi mesajı
                                   + LastSeenDate: widget'ın son isteği (panelde "çevrimiçi")
      dbo.StorefrontChatMessages   + SenderUserId: temsilci mesajını yazan kullanıcı
                                   RoleCode 3 = temsilci (CK_StorefrontChatMessages_Role 1, 2, 3)

    Var olan oturumların son mesaj bilgisi mesajlardan doldurulur.
    Önkoşul: CreateStorefrontTables.sql. API'den önce çalıştırılır.
    İdempotenttir; tekrar çalıştırılabilir. Çalıştırma: sqlcmd -f 65001
*/

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF COL_LENGTH(N'dbo.StorefrontChatSessions', N'IsAiPaused') IS NULL
    ALTER TABLE dbo.StorefrontChatSessions ADD IsAiPaused BIT NOT NULL
        CONSTRAINT DF_StorefrontChatSessions_IsAiPaused DEFAULT 0;
IF COL_LENGTH(N'dbo.StorefrontChatSessions', N'AiPausedByUserId') IS NULL
    ALTER TABLE dbo.StorefrontChatSessions ADD AiPausedByUserId UNIQUEIDENTIFIER NULL;
IF COL_LENGTH(N'dbo.StorefrontChatSessions', N'AiPausedDate') IS NULL
    ALTER TABLE dbo.StorefrontChatSessions ADD AiPausedDate DATETIME2 NULL;
IF COL_LENGTH(N'dbo.StorefrontChatSessions', N'LastMessageDate') IS NULL
    ALTER TABLE dbo.StorefrontChatSessions ADD LastMessageDate DATETIME2 NULL;
IF COL_LENGTH(N'dbo.StorefrontChatSessions', N'LastMessagePreview') IS NULL
    ALTER TABLE dbo.StorefrontChatSessions ADD LastMessagePreview NVARCHAR(200) NULL;
IF COL_LENGTH(N'dbo.StorefrontChatSessions', N'LastMessageRoleCode') IS NULL
    ALTER TABLE dbo.StorefrontChatSessions ADD LastMessageRoleCode TINYINT NULL;
IF COL_LENGTH(N'dbo.StorefrontChatSessions', N'UnreadCount') IS NULL
    ALTER TABLE dbo.StorefrontChatSessions ADD UnreadCount INT NOT NULL
        CONSTRAINT DF_StorefrontChatSessions_UnreadCount DEFAULT 0;
IF COL_LENGTH(N'dbo.StorefrontChatSessions', N'LastSeenDate') IS NULL
    ALTER TABLE dbo.StorefrontChatSessions ADD LastSeenDate DATETIME2 NULL;

IF COL_LENGTH(N'dbo.StorefrontChatMessages', N'SenderUserId') IS NULL
    ALTER TABLE dbo.StorefrontChatMessages ADD SenderUserId UNIQUEIDENTIFIER NULL;
GO

-- Temsilci rolü (3)
IF EXISTS (SELECT 1 FROM sys.check_constraints
           WHERE name = N'CK_StorefrontChatMessages_Role'
             AND definition NOT LIKE N'%3%')
    ALTER TABLE dbo.StorefrontChatMessages DROP CONSTRAINT CK_StorefrontChatMessages_Role;
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_StorefrontChatMessages_Role')
    ALTER TABLE dbo.StorefrontChatMessages ADD CONSTRAINT CK_StorefrontChatMessages_Role CHECK (RoleCode IN (1, 2, 3));
GO

-- Panel listesi: şirketin sohbetleri son mesaja göre
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_StorefrontChatSessions_CompanyLastMessage'
                                           AND object_id = OBJECT_ID(N'dbo.StorefrontChatSessions'))
    CREATE INDEX IX_StorefrontChatSessions_CompanyLastMessage
        ON dbo.StorefrontChatSessions (CompanyId, LastMessageDate DESC)
        INCLUDE (UnreadCount, IsAiPaused, LastMessageRoleCode, LastSeenDate);
GO

-- Var olan oturumların son mesajı (yalnız boş olanlar; tekrar çalıştırmada dokunulmaz)
UPDATE s
SET s.LastMessageDate = m.CreatedDate,
    s.LastMessagePreview = CASE
        WHEN LEN(t.Text) = 0 THEN CASE WHEN m.CardsJson IS NULL THEN N'' ELSE N'Kart gönderildi' END
        WHEN LEN(t.Text) > 200 THEN LEFT(t.Text, 199) + N'…'
        ELSE t.Text
    END,
    s.LastMessageRoleCode = m.RoleCode
FROM dbo.StorefrontChatSessions s
CROSS APPLY (
    SELECT TOP (1) x.CreatedDate, x.Content, x.CardsJson, x.RoleCode
    FROM dbo.StorefrontChatMessages x
    WHERE x.SessionId = s.Id
    ORDER BY x.CreatedDate DESC
) m
CROSS APPLY (SELECT LTRIM(RTRIM(REPLACE(REPLACE(m.Content, NCHAR(13), N' '), NCHAR(10), N' '))) AS Text) t
WHERE s.LastMessageDate IS NULL;
GO
